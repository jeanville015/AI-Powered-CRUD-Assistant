namespace TaskManagerApi.Assistant
{
    public sealed class GeminiOptions
    {
        public string Model { get; set; } = string.Empty;

        public string ApiKey { get; set; } = string.Empty;

        public string TimeZoneId { get; set; } = "UTC";
    }
}
