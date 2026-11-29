using System.Globalization;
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

            try
            {
                return await _client.Models.GenerateContentAsync(_model, message, config, cancellationToken);
            }
            catch (ApiException exception)
            {
                throw new HttpRequestException("Gemini could not complete the request.", exception);
            }
        }

        public void Dispose()
        {
            _client.Dispose();
        }
    }
}
