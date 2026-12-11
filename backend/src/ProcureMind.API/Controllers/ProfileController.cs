using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Auth;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IProfileService _profile;

    public ProfileController(IProfileService profile)
    {
        _profile = profile;
    }

    [HttpGet]
    public async Task<ActionResult<UserProfileViewDto>> Get(CancellationToken cancellationToken) =>
        Ok(await _profile.GetAsync(cancellationToken));

    [HttpPut]
    public async Task<ActionResult<UserProfileViewDto>> Update(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _profile.UpdateAsync(request, cancellationToken));

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        await _profile.ChangePasswordAsync(request, cancellationToken);
        return NoContent();
    }
}
