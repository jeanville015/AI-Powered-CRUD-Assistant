using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.GenAI.Types;
using TaskManagerApi.Data;
using TaskManagerApi.Models;

namespace TaskManagerApi.Assistant
{
    public sealed record AssistantResult(string Action,object Result);

    public sealed class TaskAssistantService
    {
        private static readonly JsonSerializerOptions ArgumentJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        private static readonly string[] DueDateFormats =
            ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"];

        private readonly GeminiClient _gemini;
        private readonly TaskRepository _tasks;

        public TaskAssistantService(GeminiClient gemini,TaskRepository tasks)
        {
            _gemini = gemini;
            _tasks = tasks;
        }

        public async Task<AssistantResult> HandleAsync(string message,CancellationToken cancellationToken = default)
        {
            var response = await _gemini.ProposeAsync(message, cancellationToken);
            var calls = response.FunctionCalls;

            if (calls is null || calls.Count == 0)
            {
                return string.Equals(response.Text?.Trim(), "CLARIFY", StringComparison.OrdinalIgnoreCase)
                    ? Clarify("Please describe one task action and include the details needed to carry it out.")
                    : new AssistantResult("out of scope", "I can help you create, find, update, or delete tasks.");
            }

            if (calls.Count != 1)
            {
                return Clarify("Please ask for one task operation at a time.");
            }

            var call = calls[0];

            try
            {
                return call.Name switch
                {
                    "create_task" => await CreateAsync(ReadArguments<CreateArguments>(call), cancellationToken),
                    "get_task" => await GetAsync(ReadArguments<TargetArguments>(call), cancellationToken),
                    "list_tasks" => await ListAsync(ReadArguments<ListArguments>(call), cancellationToken),
                    "update_task" => await UpdateAsync(ReadArguments<UpdateArguments>(call), cancellationToken),
                    "delete_task" => await DeleteAsync(ReadArguments<TargetArguments>(call), cancellationToken),
                    _ => Clarify("Please rephrase the task operation.")
                };
            }
            catch (JsonException)
            {
                return Clarify("I couldn't read the task details. Please rephrase your request.");
            }
        }

        private async Task<AssistantResult> CreateAsync(CreateArguments arguments,CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(arguments.Title))
            {
                return Clarify("What should I call the new task?");
            }

            if (!TryReadDueDate(arguments.DueDate, out var dueDate))
            {
                return Clarify("What is the due date for the new task?");
            }

            var task = new TaskItem
            {
                Title = arguments.Title.Trim(),
                IsDone = arguments.IsDone ?? false,
                DueDate = dueDate
            };
            var id = await _tasks.CreateAsync(task, cancellationToken);

            return new AssistantResult("create_task", $"Task {id} created.");
        }

        private async Task<AssistantResult> GetAsync(TargetArguments arguments,CancellationToken cancellationToken)
        {
            var (id, error) = await ResolveTargetAsync(arguments.Id, arguments.TargetTitle, cancellationToken);
            if (error is not null)
            {
                return error;
            }

            var task = await _tasks.GetByIdAsync(id, cancellationToken);
            return task is null ? NotFound(id) : new AssistantResult("get_task", task);
        }

        private async Task<AssistantResult> ListAsync(ListArguments arguments,CancellationToken cancellationToken)
        {
            var tasks = await _tasks.GetAllAsync(arguments.IsDone, cancellationToken);
            return new AssistantResult("list_tasks", tasks);
        }

        private async Task<AssistantResult> UpdateAsync(UpdateArguments arguments,CancellationToken cancellationToken)
        {
            var title = arguments.Title?.Trim();
            var clearDueDate = arguments.ClearDueDate is true;

            if (title is "" || !TryReadDueDate(arguments.DueDate, out var dueDate) || (clearDueDate && dueDate.HasValue))
            {
                return Clarify("Please provide a valid title or due date change.");
            }

            if (title is null && arguments.IsDone is null && dueDate is null && !clearDueDate)
            {
                return Clarify("What would you like to change about the task?");
            }

            var (id, error) = await ResolveTargetAsync(arguments.Id, arguments.TargetTitle, cancellationToken);
            if (error is not null)
            {
                return error;
            }

            var updated = await _tasks.UpdateAsync(id, title, arguments.IsDone, dueDate, clearDueDate, cancellationToken);
            if (!updated)
            {
                return NotFound(id);
            }

            if (arguments.IsDone is bool isDone && title is null && dueDate is null && !clearDueDate)
            {
                var status = isDone ? "done" : "incomplete";
                return new AssistantResult("update_task", $"Task {id} marked as {status}.");
            }

            return new AssistantResult("update_task", $"Task {id} updated.");
        }

        private async Task<AssistantResult> DeleteAsync(TargetArguments arguments,CancellationToken cancellationToken)
        {
            var (id, error) = await ResolveTargetAsync(arguments.Id, arguments.TargetTitle, cancellationToken);
            if (error is not null)
            {
                return error;
            }

            var deleted = await _tasks.DeleteAsync(id, cancellationToken);
            return deleted ? new AssistantResult("delete_task", $"Task {id} deleted.") : NotFound(id);
        }

        private async Task<(int Id, AssistantResult? Error)> ResolveTargetAsync(int? id,string? targetTitle,CancellationToken cancellationToken)
        {
            if (id.HasValue)
            {
                if (id.Value <= 0 || !string.IsNullOrWhiteSpace(targetTitle))
                {
                    return (0, Clarify("Please identify the task with one valid ID or one title."));
                }

                return (id.Value, null);
            }

            if (string.IsNullOrWhiteSpace(targetTitle))
            {
                return (0, Clarify("Which task do you mean? Please specify its ID or title."));
            }

            var matches = await _tasks.FindByTitleAsync(targetTitle, cancellationToken);
            if (matches.Count == 1)
            {
                return (matches[0].Id, null);
            }

            if (matches.Count == 0)
            {
                return (0, new AssistantResult("not_found", $"No task title matches '{targetTitle.Trim()}'."));
            }

            var choices = string.Join(", ", matches.Select(task => $"{task.Id} ({task.Title})"));
            return (0, Clarify($"I found {choices}. Please repeat your request with the task ID you meant."));
        }

        private static T ReadArguments<T>(FunctionCall call) where T : class
        {
            var arguments = call.Args ?? new Dictionary<string, object>();
            return JsonSerializer.SerializeToElement(arguments).Deserialize<T>(ArgumentJson)
                ?? throw new JsonException("Expected a task arguments object.");
        }

        private static bool TryReadDueDate(string? value,out DateTime? dueDate)
        {
            dueDate = null;
            if (value is null)
            {
                return true;
            }

            if (!DateTime.TryParseExact(value, DueDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                return false;
            }

            dueDate = parsed;
            return true;
        }

        private static AssistantResult Clarify(string message)
        {
            return new AssistantResult("clarify", message);
        }

        private static AssistantResult NotFound(int id)
        {
            return new AssistantResult("not_found", $"Task {id} was not found.");
        }

        private sealed record CreateArguments(string? Title,bool? IsDone,string? DueDate);

        private sealed record TargetArguments(int? Id,string? TargetTitle);

        private sealed record ListArguments(bool? IsDone);

        private sealed record UpdateArguments(int? Id,string? TargetTitle,string? Title,bool? IsDone,string? DueDate,bool? ClearDueDate);
    }
}
