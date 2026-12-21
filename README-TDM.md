# Study subject ingestion

Use the .NET 8 SDK, Azure Functions Core Tools v4 and an existing SQL Server database with dbo.StudySubjects (Id, SubjectName, NumberOfChapters). Build from the solution root with `dotnet build`. No schema setup is required.

## Run locally

Use separate terminals starting at the solution root.

1. Point the MVC project's existing `ConnectionStrings:DbCoreConnectionString` setting at the database. Start Redis (default localhost:6379, configurable with `Redis_HOSTNAME`) and the existing application dependencies. Run `dotnet run --project OnlineExamSystem`. Open `/StudySubjects` on the displayed URL and use Create New to add a subject.
2. Start Azurite for local Functions storage. In `src/OnlineExam.Functions/local.settings.json`, supply the same database connection in the empty `Values.SqlConnectionString` placeholder. Core Tools exposes this as an environment variable. Keep credentials out of source control and restore the empty placeholder before committing. Run the following commands.

   ```sh
   cd src/OnlineExam.Functions
   func start
   ```

3. Run `dotnet run --project src/OnlineExam.Agent`. Enter Math and 12 when prompted. The agent posts to `http://localhost:7071/api/ingest/subject` and prints `[Agent] Sent Math - 12 chapters` on success. Refresh the MVC list to see the saved subject.

The POST body is `{"subjectName":"Math","numberOfChapters":12}`. A blank name or chapter count outside 1–50 returns HTTP 400. Success returns HTTP 200 with a generated ID, for example `{"id":1,"subjectName":"Math","numberOfChapters":12,"status":"saved"}`.

## Deploy

Use a .NET 8 isolated Functions v4 app with storage configured. Set the Azure app setting `SqlConnectionString` securely and allow the app to reach SQL Server. Local settings are excluded from publishing. The endpoint accepts anonymous writes so restrict network access to trusted clients before publishing.

Sign in with `az login`, then run from the solution root:

```sh
cd src/OnlineExam.Functions
func azure functionapp publish func-onlineexam-balshabani26
```

From the solution root, `dotnet run --project src/OnlineExam.Agent -- --prod` writes to `https://func-onlineexam-balshabani26.azurewebsites.net/api/ingest/subject`. Each successful submission inserts a row.
