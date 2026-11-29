using Google.GenAI.Types;
using SchemaType = Google.GenAI.Types.Type;

namespace TaskManagerApi.Assistant
{
    internal static class TaskToolDefinitions
    {
        public static Tool Create()
        {
            var id = Field(SchemaType.Integer, "The task ID explicitly supplied by the user.");
            var targetTitle = Field(SchemaType.String, "The existing task title or its identifying words, without phrases such as 'the' or 'task'.");
            var title = Field(SchemaType.String, "The task's new title.");
            var isDone = Field(SchemaType.Boolean, "Whether the task is complete.");
            var dueDate = Field(SchemaType.String, "Due date in local ISO format, such as 2026-12-04 or 2026-12-04T15:00:00. Omit it if unspecified.");

            return new Tool
            {
                FunctionDeclarations =
                [
                    Define("create_task", "Create one new task.",
                        new Dictionary<string, Schema>
                        {
                            ["title"] = title,
                            ["isDone"] = isDone,
                            ["dueDate"] = dueDate
                        }, ["title"]),
                    Define("get_task", "Show one specific task. Supply either id or targetTitle.",
                        new Dictionary<string, Schema>
                        {
                            ["id"] = id,
                            ["targetTitle"] = targetTitle
                        }),
                    Define("list_tasks", "List tasks. Supply isDone only to filter the list by completion status.",
                        new Dictionary<string, Schema>
                        {
                            ["isDone"] = isDone
                        }),
                    Define("update_task", "Change one existing task. Supply either id or targetTitle, plus only the fields to change.",
                        new Dictionary<string, Schema>
                        {
                            ["id"] = id,
                            ["targetTitle"] = targetTitle,
                            ["title"] = title,
                            ["isDone"] = isDone,
                            ["dueDate"] = dueDate,
                            ["clearDueDate"] = Field(SchemaType.Boolean, "Set to true only if the user asks to remove the due date.")
                        }),
                    Define("delete_task", "Delete one specific task. Supply either id or targetTitle.",
                        new Dictionary<string, Schema>
                        {
                            ["id"] = id,
                            ["targetTitle"] = targetTitle
                        })
                ]
            };
        }

        private static FunctionDeclaration Define(string name,string description,Dictionary<string, Schema> properties,List<string>? required = null)
        {
            return new FunctionDeclaration
            {
                Name = name,
                Description = description,
                Parameters = new Schema
                {
                    Type = SchemaType.Object,
                    Properties = properties,
                    Required = required
                }
            };
        }

        private static Schema Field(SchemaType type,string description)
        {
            return new Schema { Type = type, Description = description };
        }
    }
}
