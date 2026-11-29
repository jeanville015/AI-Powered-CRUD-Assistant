using System.Globalization;
using System.Net;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.Options;

namespace TaskManagerApi.Assistant
{
    public sealed class GeminiClient : IDisposable
    {
        private readonly Client _client;
        private readonly string _model;
        private readonly TimeZoneInfo _timeZone;

        public GeminiClient(IOptions<GeminiOptions> options)
        {
            var settings = options.Value;

            if (string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.Model))
            {
                throw new InvalidOperationException("Configure Gemini:ApiKey and Gemini:Model.");
            }

            _model = settings.Model;
            _timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
            _client = new Client(apiKey: settings.ApiKey);
        }

        public async Task<GenerateContentResponse> ProposeAsync(string message,CancellationToken cancellationToken = default)
        {
            var today = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _timeZone)
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var instruction = $"""
                You are a task manager. Propose at most one action per request using the declared functions.
                Use only task information supplied by the user. Never invent a task ID.
                Use targetTitle for a task described by title and leave title matching to the app.
                Use isDone=false when the user asks to list incomplete tasks.
                Today's date is {today} in {_timeZone.Id}. Use local dates and times for due dates.
                Weeks start on Monday. "Next Friday" means the Friday of the following week.
                If the request is unrelated to managing tasks, make no call and respond only with OUT_OF_SCOPE.
                If a required detail is missing or the request contains multiple actions, make no call and respond only with CLARIFY.
                """;
            var config = new GenerateContentConfig
            {
                SystemInstruction = new Content { Parts = [new Part { Text = instruction }] },
                Tools = [TaskToolDefinitions.Create()]
            };

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(30));

            try
            {
                return await _client.Models.GenerateContentAsync(_model, message, config, deadline.Token);
            }
            catch (OperationCanceledException exception)
                when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new HttpRequestException(
                    "Gemini did not respond within 30 seconds. Please try again.",
                    exception,
                    HttpStatusCode.GatewayTimeout);
            }
            catch (ApiException exception)
            {
                var (status, detail) = exception.StatusCode switch
                {
                    503 => (HttpStatusCode.ServiceUnavailable, exception.Message.Split('\n', 2)[0].Trim()),
                    504 => (HttpStatusCode.GatewayTimeout, "Gemini did not respond in time. Please try again."),
                    _ => (HttpStatusCode.BadGateway, "Gemini could not complete the request.")
                };

                throw new HttpRequestException(detail, exception, status);
            }
            catch (HttpRequestException exception)
            {
                throw new HttpRequestException(
                    "Gemini could not be reached. Please try again later.",
                    exception,
                    HttpStatusCode.ServiceUnavailable);
            }
        }

        public void Dispose()
        {
            _client.Dispose();
        }
    }
}
