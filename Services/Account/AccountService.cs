using AMZN.Data.Entities;
using AMZN.DTOs.Account;
using AMZN.Repositories.Users;
using AMZN.ErrorHandling;
using AMZN.Shared.Transactions;

namespace AMZN.Services.Account;

public class AccountService
{
    private readonly IUserRepository _userRepository;
    private readonly IDeletedUserRepository _deletedUserRepository;
    private readonly ITransactionManager _transactionManager;

    public AccountService(
        IUserRepository userRepository,
        IDeletedUserRepository deletedUserRepository,
        ITransactionManager transactionManager)
    {
        _userRepository = userRepository;
        _deletedUserRepository = deletedUserRepository;
        _transactionManager = transactionManager;
    }

    public async Task<ProfileResponseDto?> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var user = await _userRepository.GetUserByIdAsync(userId, ct);
        return user is null ? null : MapToProfileDto(user);
    }

    public async Task<ProfileResponseDto?> UpdateProfileAsync(
        Guid userId, UpdateProfileRequestDto request, CancellationToken ct)
    {
        var user = await _userRepository.GetUserByIdAsync(userId, ct);
        if (user is null)
            return null;

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.BirthDate = request.BirthDate;

        await _userRepository.SaveChangesAsync(ct);
        return MapToProfileDto(user);
    }

    private static ProfileResponseDto MapToProfileDto(User user)
    {
        return new ProfileResponseDto
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Role = user.Role.ToString(),
            PhoneNumber = user.PhoneNumber,
            BirthDate = user.BirthDate,
            // SQL Server datetime2 не сохраняет Kind, а дата регистрации записана в UTC.
            CreatedAt = DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc)
        };
    }

    public async Task DeleteUserAsync(Guid userId)
    {
        var user = await _userRepository.GetUserByIdAsync(userId);
        if (user == null)
        {
            throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);
        }

        DeletedUser deletedUser = new()
        {
            Id = Guid.NewGuid(),
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            BirthDate = user.BirthDate,
            DeletedAt = DateTime.UtcNow,
        };
        await _userRepository.DeleteUserAsync(user);
        await _deletedUserRepository.AddAsync(deletedUser);
    }

    public async Task<PaymentMethodResponseDto> AddPaymentMethod(PaymentMethodRequestDto dto, Guid userId)
    {
        return await _transactionManager.ExecuteAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(userId);
            if (user == null)
            {
                throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);
            }

            user.PaymentMethods = await _userRepository.GetUserPaymentMethodsAsync(user);
            if (user.PaymentMethods.Any(pm => pm.CardNumber == dto.CardNumber))
            {
                throw new ApiException(ErrorCodes.ValidationError, "Card number already exists",
                    StatusCodes.Status409Conflict);
            }

            if (dto.ExpirationDate < DateOnly.FromDateTime(DateTime.Now))
            {
                throw new ApiException(ErrorCodes.ValidationError, "Expiration date must be in the future",
                    StatusCodes.Status406NotAcceptable);
            }

            PaymentMethod paymentMethod = new()
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                CardNumber = dto.CardNumber,
                ExpirationDate = dto.ExpirationDate,
                IsDefault = dto.IsDefault,
                User = user
            };
            if (paymentMethod.IsDefault)
            {
                _userRepository.SetDefaultPaymentMethod(paymentMethod, user);
            }

            await _userRepository.AddPaymentMethodAsync(paymentMethod, user);
            return new PaymentMethodResponseDto()
            {
                Id = paymentMethod.Id,
                CardNumber = paymentMethod.CardNumber,
                HolderFirstName = user.FirstName,
                HolderLastName = user.LastName,
                ExpirationDate = paymentMethod.ExpirationDate,
                IsDefault = paymentMethod.IsDefault,
            };
        });
    }

    public async Task<List<PaymentMethodResponseDto>> GetUserPaymentMethods(Guid userId)
    {
        var user = await _userRepository.GetUserByIdAsync(userId);
        if (user == null)
        {
            throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);
        }

        var paymentMethods = await _userRepository.GetUserPaymentMethodsAsync(user);
        return paymentMethods.Select(pm => new PaymentMethodResponseDto()
        {
            Id = pm.Id,
            CardNumber = pm.CardNumber,
            HolderFirstName = user.FirstName,
            HolderLastName = user.LastName,
            ExpirationDate = pm.ExpirationDate,
            IsDefault = pm.IsDefault,
        }).ToList();
    }

    public async Task<DeliveryAddressResponseDto> AddDeliveryAddress(DeliveryAddressRequestDto dto, Guid userId)
    {
        return await _transactionManager.ExecuteAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(userId);
            if (user == null)
            {
                throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);
            }

            user.DeliveryAddresses = await _userRepository.GetUserDeliveryAddressesAsync(user);
            if (user.DeliveryAddresses.Any(da => da.Address == dto.StreetAddress))
            {
                throw new ApiException(ErrorCodes.ValidationError, "Address already exists",
                    StatusCodes.Status409Conflict);
            }

            DeliveryAddress deliveryAddress = new()
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Address = dto.StreetAddress,
                City = dto.City,
                PostalCode = dto.PostalCode,
                Country = dto.Country,
                State = dto.State,
                PhoneNumber = dto.PhoneNumber,
                IsDefault = dto.IsDefault,
                User = user
            };

            if (deliveryAddress.IsDefault)
            {
                _userRepository.SetDefaultDeliveryAddress(deliveryAddress, user);
            }

            await _userRepository.AddDeliveryAddressAsync(deliveryAddress, user);

            return new DeliveryAddressResponseDto()
            {
                Id = deliveryAddress.Id,
                FirstName = deliveryAddress.FirstName,
                LastName = deliveryAddress.LastName,
                Address = deliveryAddress.Address,
                City = deliveryAddress.City,
                PostalCode = deliveryAddress.PostalCode,
                Country = deliveryAddress.Country,
                State = deliveryAddress.State,
                PhoneNumber = deliveryAddress.PhoneNumber,
                IsDefault = deliveryAddress.IsDefault,
            };
        });
    }

    public async Task<List<DeliveryAddressResponseDto>> GetUserDeliveryAddresses(Guid userId)
    {
        var user = await _userRepository.GetUserByIdAsync(userId);
        if (user == null)
        {
            throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);
        }

        var deliveryAddresses = await _userRepository.GetUserDeliveryAddressesAsync(user);
        /*return deliveryAddresses.Select(da => new DeliveryAddressResponseDto()
        {
            Id = da.Id,
            FirstName = da.FirstName,
            LastName = da.LastName,
            Address = da.Address,
            City = da.City,
            PostalCode = da.PostalCode,
            Country = da.Country,
            State = da.State,
            PhoneNumber = da.PhoneNumber,
            IsDefault = da.IsDefault,
        }).ToList();*/
        var response = new List<DeliveryAddressResponseDto>();
        foreach (var da in deliveryAddresses)
        {
            var dto = new DeliveryAddressResponseDto()
            {
                Id = da.Id,
                FirstName = da.FirstName,
                LastName = da.LastName,
                Address = da.Address,
                City = da.City,
                PostalCode = da.PostalCode,
                Country = da.Country,
                State = da.State,
                PhoneNumber = da.PhoneNumber,
                IsDefault = da.IsDefault,
            };
            response.Add(dto);
        }
        return response;
    }
}
