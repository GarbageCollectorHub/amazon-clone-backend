using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AMZN.DTOs.Account;
using AMZN.ErrorHandling;
using AMZN.Extensions;
using AMZN.Services.Account;

namespace AMZN.Controllers.Api;

[Route("api/account")]
[Authorize]
[EnableRateLimiting(RateLimitingExtensions.AccountApiPolicy)]
[ApiController]
public class AccountController(AccountService accounts) : ControllerBase
{
    [HttpGet("profile")]
    public async Task<ActionResult<ProfileResponseDto>> GetProfile(CancellationToken ct)
    {
        Guid userId = User.GetRequiredUserId();
        return ProfileResult(await accounts.GetProfileAsync(userId, ct));
    }

    [HttpPut("profile")]
    public async Task<ActionResult<ProfileResponseDto>> UpdateProfile(
        [FromBody] UpdateProfileRequestDto request, CancellationToken ct)
    {
        Guid userId = User.GetRequiredUserId();
        return ProfileResult(await accounts.UpdateProfileAsync(userId, request, ct));
    }

    [HttpPut("email")]
    public async Task<IActionResult> ChangeEmail([FromBody] ChangeEmailRequestDto request, CancellationToken ct)
    {
        var result = await accounts.ChangeEmailAsync(User.GetRequiredUserId(), request, ct);
        return AccountResponse(result);
    }

    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request, CancellationToken ct)
    {
        var result = await accounts.ChangePasswordAsync(User.GetRequiredUserId(), request, ct);
        return AccountResponse(result);
    }

    [HttpPost("~/api/user/delete")]
    public async Task<IActionResult> DeleteUser([FromBody] DeleteAccountRequestDto request)
    {
        var result = await accounts.DeleteUserAsync(User.GetRequiredUserId(), request.CurrentPassword);
        return AccountResponse(result, StatusCodes.Status200OK);
    }

    [HttpPost("~/api/user/addPaymentMethod")]
    public async Task<ActionResult<PaymentMethodResponseDto>> AddPaymentMethod(
        [FromBody] PaymentMethodRequestDto request)
    {
        var userId = User.GetRequiredUserId();
        PaymentMethodResponseDto response = await accounts.AddPaymentMethod(request, userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    [HttpGet("~/api/user/getPaymentMethods")]
    public async Task<ActionResult<List<PaymentMethodResponseDto>>> GetPaymentMethods()
    {
        var userId = User.GetRequiredUserId();
        List<PaymentMethodResponseDto> response = await accounts.GetUserPaymentMethods(userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    [HttpPost("~/api/user/addDeliveryAddress")]
    public async Task<ActionResult<DeliveryAddressResponseDto>> AddDeliveryAddress(
        [FromBody] DeliveryAddressRequestDto request)
    {
        var userId = User.GetRequiredUserId();
        DeliveryAddressResponseDto response = await accounts.AddDeliveryAddress(request, userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    [HttpGet("~/api/user/getDeliveryAddresses")]
    public async Task<ActionResult<List<DeliveryAddressResponseDto>>> GetDeliveryAddresses()
    {
        var userId = User.GetRequiredUserId();
        List<DeliveryAddressResponseDto> response = await accounts.GetUserDeliveryAddresses(userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    private ActionResult<ProfileResponseDto> ProfileResult(ProfileResponseDto? profile)
    {
        if (profile is null)
            throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);

        return Ok(profile);
    }

    private IActionResult AccountResponse(AccountChangeResult result, int successStatus = StatusCodes.Status204NoContent)
    {
        if (result == AccountChangeResult.Success)
        {
            Response.DeleteSessionCookies();
            return StatusCode(successStatus);
        }

        string message = result.GetErrorMessage();
        throw result switch
        {
            AccountChangeResult.UserNotFound => new ApiException(ErrorCodes.UserNotFound, message, StatusCodes.Status404NotFound),
            AccountChangeResult.EmailTaken => new ApiException(ErrorCodes.AuthEmailTaken, message, StatusCodes.Status409Conflict),
            AccountChangeResult.IncorrectPassword => new ApiException(ErrorCodes.AuthInvalidCredentials, message, StatusCodes.Status400BadRequest),
            _ => new ApiException(ErrorCodes.ValidationError, message, StatusCodes.Status400BadRequest)
        };
    }
}
