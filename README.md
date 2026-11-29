
HOW TO RUN THE PROJECT LOCALLY (Including API key setup)
1. Install the .NET 8 SDK and SQL Server Express.

2. In SQL Server Management Studio, create a database named TaskManagerDb. Select that database and run the table script. [create-table-script.sql](/C:/Temp/AI-Powered-CRUD-Assistant/SQL-scripts/create-table-script.sql)

3. Set ConnectionStrings:TaskDatabase to your SQL Server instance and database name. The checked-in setting points to PC-21\SQLEXPRESS, so use your own instance name if you’re running on another machine. [appsettings.json](/C:/Temp/AI-Powered-CRUD-Assistant/appsettings.json)

4. From the folder containing the .csproj file, run these commands. Replace YOUR_GEMINI_API_KEY with your actual key. User Secrets stores the key outside the repository.

Powershell commands:
dotnet user-secrets set "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"
dotnet restore --source https://api.nuget.org/v3/index.json
dotnet run --no-restore --launch-profile https

5. Open Swagger UI. To try the assistant, send {"message":"Show me everything that's not done yet"} to POST /api/assistant. If your browser rejects the local HTTPS certificate, run dotnet dev-certs https --trust and reopen Swagger.

WHICH AI PROVIDER YOU USED AND WHY
-I used the Google Gemini API with gemini-3.1-flash-lite. It simplified my development setup because I could use one model for both selecting a CRUD function and detecting unrelated questions. In the GPT-based setup I was considering, I planned to use a separate model for unrelated-question detection.

A SHORT EXPLANATION OF YOUR ARCHITECTURE
The project is an ASP.NET Core Web API backed by SQL Server. TasksController exposes the baseline /api/tasks endpoints and calls TaskRepository directly.

AssistantController accepts plain-English messages at POST /api/assistant. GeminiClient sends the message and the available function definitions to Gemini. TaskAssistantService validates the proposed arguments, resolves task references, and calls the appropriate repository method. Both controllers share TaskRepository, which performs database operations using parameterized SQL.

SHORT ANSWER QUESTIONS:
1. Why shouldn’t the AI model have direct database or SQL access?
The model can misunderstand a request or follow misleading instructions in user input. With direct database access it could expose data,update the wrong records, or delete more tasks than the user intended. In this project, Gemini proposes a named function and its arguments. The C# backend validates those arguments and executes a predefined operation using parameterized SQL.

2. Which create_task fields are required or optional, and why?
- title is required because each task needs a name. If the title is missing or blank, the assistant asks what to call the task.
- isDone is optional because new tasks default to false.
- dueDate is optional because tasks can be created without a deadline. If omitted, it stays null.

3. What would I add to make the project safer?
I would require explicit confirmation before deleting a task. The API would show the task’s ID and title, then wait for the user to confirm that specific deletion. This would help prevent accidental deletions if the assistant misunderstood the request.

ERROR HANDLING SCENARIOS
1. Unrelated message
For a question like “What’s the capital of France?”, the prompt directs Gemini to return OUT_OF_SCOPE with zero function calls. When the service receives zero calls, it checks for CLARIFY first. Otherwise it returns action: "out of scope" with a short message about what the assistant can do. The request ends there, before SQL execution.
/C:/Temp/AI-Powered-CRUD-Assistant/Assistant/GeminiClient.cs; line 33
/C:/Temp/AI-Powered-CRUD-Assistant/Assistant/TaskAssistantService.cs; line 37

2. Task that doesn’t exist
For “Mark task 999 as done,” the repository runs the update using task ID 999. When SQL reports zero affected rows, the service returns action: "not_found" with Task 999 was not found. Reads and deletes have equivalent checks.
/C:/Temp/AI-Powered-CRUD-Assistant/Assistant/TaskAssistantService.cs; Line 131

3. Ambiguous task reference
For “Delete the report task,” the service searches for titles containing report, ignoring case. When multiple tasks match, it returns action: "clarify", lists their IDs and titles, and asks the user to repeat the request with an ID. The delete proceeds only when the service resolves a single target.
/C:/Temp/AI-Powered-CRUD-Assistant/Assistant/TaskAssistantService.cs; line 175
/C:/Temp/AI-Powered-CRUD-Assistant/Data/TaskRepository.cs line 174

4. Missing or invalid AI arguments
The service deserializes the tool arguments into typed C# objects and returns clarify when it encounters an unexpected field or an invalid value type. It also checks the values before writing to SQL. For example, a missing or blank title for create_task produces “What should I call the new task?”
/C:/Temp/AI-Powered-CRUD-Assistant/Assistant/TaskAssistantService.cs; line 190, line 69	

5. Gemini is unavailable or times out
The Gemini client sets a 30-second deadline. A request that hits that deadline returns 504 Gateway Timeout. Gemini overload or an unreachable Gemini endpoint returns 503 Service Unavailable. Other Gemini API errors map to 502 Bad Gateway. The controller sends a structured ProblemDetails response with the status and message.
/C:/Temp/AI-Powered-CRUD-Assistant/Assistant/GeminiClient.cs; line 49

6. SQL-like text in an argument
The repository uses fixed SQL statements and binds the title separately as an NVarChar parameter named @Title. SQL Server treats a title such as Review O'Brien's SELECT query as text, preserving the apostrophe and keyword. Parameter binding provides the protection.
/C:/Temp/AI-Powered-CRUD-Assistant/Data/TaskRepository.cs; line 86, line 142
