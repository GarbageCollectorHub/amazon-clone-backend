using System.Security.Claims;
using AMZN.Controllers.Api;
using AMZN.DTOs.Auth;
using AMZN.ErrorHandling;
using AMZN.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace AMZN.Tests.Unit.Auth;

public class MeTests
{
    private const string Id = "11111111-1111-1111-1111-111111111111";

    // Старый токен без имени остаётся действительным. В новом токене оба имени доступны без БД.
    [Theory]
    [InlineData(null, null)]
    [InlineData("Jane", "Smith")]
    public void Me_ReturnsSessionClaims(string? firstName, string? lastName)
    {
        var controller = CreateController(Id, "seller@example.test", "User");
        var identity = Assert.IsType<ClaimsIdentity>(controller.User.Identity);
        if (firstName != null) identity.AddClaim(new Claim(ClaimTypes.GivenName, firstName));
        if (lastName != null) identity.AddClaim(new Claim(ClaimTypes.Surname, lastName));

        var response = Assert.IsType<OkObjectResult>(controller.Me().Result);
        var me = Assert.IsType<MeResponseDto>(response.Value);

        Assert.Equal(Guid.Parse(Id), me.Id);
        Assert.Equal("seller@example.test", me.Email);
        Assert.Equal("User", me.Role);
        Assert.Equal(firstName, me.FirstName);
        Assert.Equal(lastName, me.LastName);
    }

    // Отсутствующий или некорректный обязательный claim даёт одну и ту же ошибку 401.
    [Theory]
    [InlineData(null, "seller@example.test", "User")]
    [InlineData("invalid", "seller@example.test", "User")]
    [InlineData(Id, null, "User")]
    [InlineData(Id, " ", "User")]
    [InlineData(Id, "seller@example.test", null)]
    [InlineData(Id, "seller@example.test", " ")]
    public void Me_RejectsInvalidClaims(string? id, string? email, string? role)
    {
        var controller = CreateController(id, email, role);

        var error = Assert.Throws<ApiException>(() => controller.Me());

        Assert.Equal(StatusCodes.Status401Unauthorized, error.StatusCode);
        Assert.Equal(ErrorCodes.AuthClaimsInvalid, error.Code);
    }

    private static AuthController CreateController(string? id, string? email, string? role)
    {
        var identity = new ClaimsIdentity("Test");
        if (id != null) identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, id));
        if (email != null) identity.AddClaim(new Claim(ClaimTypes.Email, email));
        if (role != null) identity.AddClaim(new Claim(ClaimTypes.Role, role));

        return new AuthController(new Mock<IAuthService>(MockBehavior.Strict).Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }
}
