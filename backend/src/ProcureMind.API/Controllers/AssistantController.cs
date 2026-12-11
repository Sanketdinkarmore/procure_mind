using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/assistant")]
[Authorize]
public class AssistantController : ControllerBase
{
    private readonly IAssistantService _assistant;

    public AssistantController(IAssistantService assistant)
    {
        _assistant = assistant;
    }

    [HttpPost("ask")]
    public async Task<ActionResult<AssistantResponse>> Ask(
        [FromBody] AssistantAskRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _assistant.AskAsync(request.Question, cancellationToken));
}