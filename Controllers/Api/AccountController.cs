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
public class AccountController : ControllerBase
{
    private readonly AccountService _accountService;

    public AccountController(
        AccountService accountService)
    {
        _accountService = accountService;
    }

    [HttpGet("profile")]
    public async Task<ActionResult<ProfileResponseDto>> GetProfile(CancellationToken ct)
    {
        Guid userId = User.GetRequiredUserId();
        return ProfileResult(await _accountService.GetProfileAsync(userId, ct));
    }

    [HttpPut("profile")]
    public async Task<ActionResult<ProfileResponseDto>> UpdateProfile(
        [FromBody] UpdateProfileRequestDto request, CancellationToken ct)
    {
        Guid userId = User.GetRequiredUserId();
        return ProfileResult(await _accountService.UpdateProfileAsync(userId, request, ct));
    }

    private ActionResult<ProfileResponseDto> ProfileResult(ProfileResponseDto? profile)
    {
        if (profile is null)
            throw new ApiException(ErrorCodes.UserNotFound, "User not found", StatusCodes.Status404NotFound);

        return Ok(profile);
    }

    // POST api/user/delete
    [HttpPost("~/api/user/delete")]
    public async Task<ActionResult> DeleteUser()
    {
        var userId = User.GetRequiredUserId();
        await _accountService.DeleteUserAsync(userId);
        return StatusCode(StatusCodes.Status200OK);
    }

    // POST api/user/addPaymentMethod
    [HttpPost("~/api/user/addPaymentMethod")]
    public async Task<ActionResult<PaymentMethodResponseDto>> AddPaymentMethod(
        [FromBody] PaymentMethodRequestDto request)
    {
        var userId = User.GetRequiredUserId();
        PaymentMethodResponseDto response = await _accountService.AddPaymentMethod(request, userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    // GET api/user/getPaymentMethods
    [HttpGet("~/api/user/getPaymentMethods")]
    public async Task<ActionResult<List<PaymentMethodResponseDto>>> GetPaymentMethods()
    {
        var userId = User.GetRequiredUserId();
        List<PaymentMethodResponseDto> response = await _accountService.GetUserPaymentMethods(userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    // POST api/user/addDeliveryAddress
    [HttpPost("~/api/user/addDeliveryAddress")]
    public async Task<ActionResult<DeliveryAddressResponseDto>> AddDeliveryAddress(
        [FromBody] DeliveryAddressRequestDto request)
    {
        var userId = User.GetRequiredUserId();
        DeliveryAddressResponseDto response = await _accountService.AddDeliveryAddress(request, userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }

    // GET api/user/getDeliveryAddresses
    [HttpGet("~/api/user/getDeliveryAddresses")]
    public async Task<ActionResult<List<DeliveryAddressResponseDto>>> GetDeliveryAddresses()
    {
        var userId = User.GetRequiredUserId();
        List<DeliveryAddressResponseDto> response = await _accountService.GetUserDeliveryAddresses(userId);
        return StatusCode(StatusCodes.Status200OK, response);
    }
}
