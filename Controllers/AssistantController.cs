using System.ComponentModel.DataAnnotations;
using System.Net;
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
        [ProducesResponseType(typeof(AssistantResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout)]
        public async Task<ActionResult<AssistantResult>> PostAsync(AssistantRequest request,CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await _assistant.HandleAsync(request.Message, cancellationToken));
            }
            catch (HttpRequestException exception)
            {
                var statusCode = (int)(exception.StatusCode ?? HttpStatusCode.BadGateway);

                return Problem(statusCode: statusCode, title: "Gemini request failed", detail: exception.Message);
            }
        }

        public sealed class AssistantRequest
        {
            [Required]
            public string Message { get; init; } = string.Empty;
        }
    }
}
