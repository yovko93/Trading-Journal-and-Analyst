using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Abstractions;
using TradingCoach.Contracts.Authentication;
using TradingCoach.Infrastructure.Identity;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    ICurrentUser currentUser,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<CurrentUserResponse> Me() =>
        Ok(new CurrentUserResponse(currentUser.UserId, currentUser.Email!));

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(currentUser.UserId.ToString());
        if (user is not null)
        {
            var result = await userManager.UpdateSecurityStampAsync(user);
            if (!result.Succeeded)
            {
                return Problem(
                    title: "Logout failed",
                    detail: "The authentication session could not be invalidated.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        return NoContent();
    }
}
