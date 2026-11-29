using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using TaskManagerApi.Models;

namespace TaskManagerApi.Data
{
    public class TaskRepository
    {
        private readonly string _connectionString;

        public TaskRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("TaskDatabase")
                ?? throw new InvalidOperationException(
                    "The TaskDatabase connection string is missing.");
        }

        public async Task<IReadOnlyList<TaskItem>> GetAllAsync(bool? isDone = null,CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT Id, Title, IsDone, DueDate
                FROM dbo.Tasks
                WHERE @IsDone IS NULL OR IsDone = @IsDone
                ORDER BY Id;
                """;

            var tasks = new List<TaskItem>();

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@IsDone", SqlDbType.Bit).Value =
                    (object?)isDone ?? DBNull.Value;

                await connection.OpenAsync(cancellationToken);
                using var reader = await command.ExecuteReaderAsync(cancellationToken);

                while (await reader.ReadAsync(cancellationToken))
                {
                    tasks.Add(ReadTask(reader));
                }
            }

            return tasks;
        }

        public async Task<TaskItem?> GetByIdAsync(int id,CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT Id, Title, IsDone, DueDate
                FROM dbo.Tasks
                WHERE Id = @Id;
                """;

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@Id", SqlDbType.Int).Value = id;

                await connection.OpenAsync(cancellationToken);
                using var reader = await command.ExecuteReaderAsync(cancellationToken);

                return await reader.ReadAsync(cancellationToken) ? ReadTask(reader) : null;
            }
        }

        public async Task<int> CreateAsync(TaskItem task,CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(task.Title);

            const string sql = """
                INSERT INTO dbo.Tasks (Title, IsDone, DueDate)
                OUTPUT INSERTED.Id
                VALUES (@Title, @IsDone, @DueDate);
                """;

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@Title", SqlDbType.NVarChar, -1).Value = task.Title;
                command.Parameters.Add("@IsDone", SqlDbType.Bit).Value = task.IsDone;

                var dueDateParameter = command.Parameters.Add("@DueDate", SqlDbType.DateTime2);
                dueDateParameter.Scale = 7;
                dueDateParameter.Value = (object?)task.DueDate ?? DBNull.Value;

                await connection.OpenAsync(cancellationToken);
                var result = await command.ExecuteScalarAsync(cancellationToken);

                return result is int id
                    ? id
                    : throw new InvalidOperationException("SQL Server did not return the new task ID.");
            }
        }

        public Task<bool> ReplaceAsync(int id,TaskItem task,CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(task.Title);

            return UpdateAsync(
                id,
                title: task.Title,
                isDone: task.IsDone,
                dueDate: task.DueDate,
                clearDueDate: task.DueDate is null,
                cancellationToken: cancellationToken);
        }

        public async Task<bool> UpdateAsync(int id,string? title = null,bool? isDone = null,DateTime? dueDate = null,bool clearDueDate = false,CancellationToken cancellationToken = default)
        {
            if (title is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(title);
            }

            if (clearDueDate && dueDate.HasValue)
            {
                throw new ArgumentException("Choose either a new due date or clearing the due date.");
            }

            const string sql = """
                UPDATE dbo.Tasks
                SET Title = COALESCE(@Title, Title),
                    IsDone = COALESCE(@IsDone, IsDone),
                    DueDate = CASE
                        WHEN @ClearDueDate = 1 THEN NULL
                        ELSE COALESCE(@DueDate, DueDate)
                    END
                WHERE Id = @Id;
                """;

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
                command.Parameters.Add("@Title", SqlDbType.NVarChar, -1).Value =
                    (object?)title ?? DBNull.Value;
                command.Parameters.Add("@IsDone", SqlDbType.Bit).Value =
                    (object?)isDone ?? DBNull.Value;
                command.Parameters.Add("@ClearDueDate", SqlDbType.Bit).Value = clearDueDate;

                var dueDateParameter = command.Parameters.Add("@DueDate", SqlDbType.DateTime2);
                dueDateParameter.Scale = 7;
                dueDateParameter.Value = (object?)dueDate ?? DBNull.Value;

                await connection.OpenAsync(cancellationToken);
                return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
            }
        }

        public async Task<bool> DeleteAsync(int id,CancellationToken cancellationToken = default)
        {
            const string sql = """
                DELETE FROM dbo.Tasks
                WHERE Id = @Id;
                """;

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@Id", SqlDbType.Int).Value = id;

                await connection.OpenAsync(cancellationToken);
                return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
            }
        }

        public async Task<IReadOnlyList<TaskItem>> FindByTitleAsync(string titleFragment,CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(titleFragment);

            var searchText = titleFragment.Trim();
            var tasks = await GetAllAsync(cancellationToken: cancellationToken);

            return tasks
                .Where(task => task.Title.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        private static TaskItem ReadTask(SqlDataReader reader)
        {
            return new TaskItem
            {
                Id = reader.GetInt32(0),
                Title = reader.GetString(1),
                IsDone = reader.GetBoolean(2),
                DueDate = reader.IsDBNull(3) ? null : reader.GetDateTime(3)
            };
        }
    }
}
