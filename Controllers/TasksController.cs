using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using TaskManagerApi.Data;
using TaskManagerApi.Models;

namespace TaskManagerApi.Controllers
{
    [ApiController]
    [Route("api/tasks")]
    public sealed class TasksController : ControllerBase
    {
        private readonly TaskRepository _tasks;

        public TasksController(TaskRepository tasks)
        {
            _tasks = tasks;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<TaskItem>>> GetAll( CancellationToken cancellationToken)
        {
            var tasks = await _tasks.GetAllAsync(cancellationToken: cancellationToken);
            return Ok(tasks);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<TaskItem>> GetById(
            int id, CancellationToken cancellationToken)
        {
            var task = await _tasks.GetByIdAsync(id, cancellationToken);
            return task is null ? NotFound() : Ok(task);
        }

        [HttpPost]
        public async Task<ActionResult<TaskItem>> Create(
            [FromBody] TaskRequest request, CancellationToken cancellationToken)
        {
            var task = request.ToTaskItem();
            task.Id = await _tasks.CreateAsync(task, cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id = task.Id }, task);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Replace(
            int id, [FromBody] TaskRequest request, CancellationToken cancellationToken)
        {
            var updated = await _tasks.ReplaceAsync(id, request.ToTaskItem(), cancellationToken);
            return updated ? NoContent() : NotFound();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(
            int id, CancellationToken cancellationToken)
        {
            var deleted = await _tasks.DeleteAsync(id, cancellationToken);
            return deleted ? NoContent() : NotFound();
        }

        public sealed class TaskRequest
        {
            [Required]
            public string Title { get; init; } = string.Empty;

            public bool IsDone { get; init; }

            public DateTime? DueDate { get; init; }

            public TaskItem ToTaskItem() => new TaskItem
            {
                Title = Title,
                IsDone = IsDone,
                DueDate = DueDate
            };
        }
    }
}
