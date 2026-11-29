using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using TaskManagerApi.Assistant;

namespace TaskManagerApi.Controllers
{
    [ApiController]
    [Route("api/assistant")]
    public sealed class AssistantController : ControllerBase
    {
        private readonly TaskAssistantService _assistant;

        public AssistantController(TaskAssistantService assistant)
        {
            _assistant = assistant;
        }

        [HttpPost]
        public async Task<ActionResult<AssistantResult>> PostAsync(AssistantRequest request,CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await _assistant.HandleAsync(request.Message, cancellationToken));
            }
            catch (HttpRequestException)
            {
                return Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: "Gemini could not complete the request.");
            }
        }

        public sealed class AssistantRequest
        {
            [Required]
            public string Message { get; init; } = string.Empty;
        }
    }
}
