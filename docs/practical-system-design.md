# Practical system design with OnlineExamSystem

**Five modules · 10 workshops · 30 hours · C# and SQL experience assumed**

An instructor imports a subject, configures an exam and watches a class submit at the deadline. Can every learner recover the right score if a server disappears? Build an answer over ten workshops using the same set of attempts throughout.

The starting point is commit `0edef12`. The experiments, workload and acceptance targets below are course assignments. Measure the baseline before changing code. A reproducible failure is a useful baseline.

## Prepare a lab environment

Use the .NET 11 SDK selected by [global.json](../global.json), SQL Server LocalDB for the flow checks, Azure Functions Core Tools v4, Azurite for local storage, Redis for MVC sessions and Docker Compose for the infrastructure labs. Use disposable data and local endpoints. Check the Function and MVC database settings before writing. [Examiner setup](examiner-module.md) explains why historical migrations alone may leave the admin schema incomplete. Verify the tables against the current EF model before using a fresh database.

Run the executable checks from the repository root. Record the commit and first failure for each.

```powershell
dotnet run --project tests/DomainChecks
dotnet run --project tests/DomainIntegrationChecks
dotnet run --project tests/ExaminerFlowChecks
docker compose config --services
```

Spend 20 minutes predicting behavior, 30 tracing code, 90 running an experiment, 25 comparing designs and 15 defending a decision. Keep one lab notebook with the hypothesis, reproduction steps, observed evidence, proposed change and regression check for each week.

## 1. Understanding the Foundations of System Design

[Open the detailed lesson, worked examples and exercises](module-01-foundations.md)

Start with the learner, instructor and operator. Draw the system boundary and identify who owns each record. Agree on a correctness rule and a measurable latency goal for each user journey.

### Workshop 1 · What happens when the client misses a successful reply?

Trace [the agent](../src/OnlineExam.Agent/Program.cs) and [the Function](../src/OnlineExam.Functions/IngestStudySubjectFunction.cs). Draw the SQL commit and HTTP response as separate events. Use a local disposable database. Check the Function's SqlConnectionString and start Azurite if AzureWebJobsStorage uses development storage.

Run `dotnet run --project src/OnlineExam.Functions` and confirm the printed HTTP route. In a second terminal run `dotnet run --project src/OnlineExam.Agent` without the production flag. Compare the console output with this direct request.

```powershell
$uri = 'http://localhost:7071/api/ingest/subject'
$body = @{ subjectName = '  Lab Physics  '; numberOfChapters = 4 } | ConvertTo-Json
Invoke-RestMethod -Uri $uri -Method Post -ContentType 'application/json' -Body $body
```

| Experiment | Evidence |
|---|---|
| Valid input | HTTP 200, trimmed name, returned ID and matching SQL row |
| Blank name, malformed JSON, 0 or 51 chapters | HTTP 400 and no inserted row |
| 1 and 50 chapters with distinct names | Both boundaries accepted |
| Discard a successful reply and replay the request | Record IDs, errors and row count |

**Deliverable** — A sequence diagram and contract test. Propose a request ID scoped to the caller. Define what happens when the same ID arrives with different data.

### Workshop 2 · Who owns exam validity?

Read [DDD notes](DDD.md) and [domain checks](../tests/DomainChecks/Program.cs). Configure two sections of three questions each. Let both draw from the same five eligible questions. Sketch where section rules can be validated and where the full question pool becomes necessary.

**Lab** — Add a failing builder check, then supply a sixth eligible question. Verify six distinct selections and section quotas. Try an option set with two correct answers. Check the learner response for answer-key leakage.

**Deliverable** — A rule-to-owner table and automated checks showing that invalid configurations cannot produce a partial attempt.

## 2. Building the Blocks of Scalable Architecture

### Workshop 3 · Which save wins?

Use [flow checks](../tests/ExaminerFlowChecks/Program.cs) to model two tabs loading the same attempt. Save in A, submit in B using its stale version, then reload and retry. Edit a source question after the attempt starts.

**Deliverable** — Draw the attempt state machine with transaction boundaries. Demonstrate that a stale write cannot silently erase A's answers, a repeated submission leaves the final state intact and grading uses the original key. Compare snapshot storage cost with versioned references.

### Workshop 4 · How fast must grading run?

Inspect [the evaluation worker](../ServicesClasseslibrary/WorkerServices/ExamEvaluation/JobExecuting/AttemptEvaluationWorker.cs) and [shared loop](../ServicesClasseslibrary/WorkerServices/Messaging/BackgroundWorkerLoop.cs). Model 3,000 submissions over 60 seconds. At 50 arrivals/s and 35 completions/s, an initially empty queue accumulates 900 attempts and needs about 26 seconds to drain after arrivals stop, assuming constant throughput.

**Lab** — Seed a smaller batch, measure completion rate with one and two workers, and restart one mid-batch. Record oldest pending age and duplicate grading effects. Separate polling delay from processing time.

**Deliverable** — A backlog chart and worker-count recommendation. Explain any gap between predicted and observed drain time.

## 3. Mastering Caching and Performance Optimization

### Workshop 5 · Where does the time go?

Trace [StudySubjectsController.Index](../OnlineExamSystem/Controllers/StudySubjectsController.cs) through the service to SQL. Check [Startup](../OnlineExamSystem/Startup.cs) for Redis registration. Distinguish session storage from caching the subject list. Verify what each request actually reads.

**Lab** — Seed a fixed set of 200 synthetic subjects. Warm up the application, then run 100 authenticated list requests at concurrency 1 and again at 10. Confirm that responses contain the expected subjects. Record median and p95 latency, SQL queries per request, response size and errors. Inspect the generated query and execution plan. Try one change such as projecting only displayed columns. Repeat with the same data and concurrency.

**Deliverable** — A before/after table and a decision on whether Redis is worth testing. Explain which part of total latency your change addresses.

### Workshop 6 · How stale can the subject list be?

Prototype cache-aside for the subject list. Cache only the required DTO fields under a versioned key scoped to the data the caller can see. On a miss, read SQL and populate Redis with a 30-second expiry. Keep session keys separate. Invalidate after successful MVC writes. Trace imports that bypass MVC and design an invalidation strategy.

**Lab** — Repeat workshop 5 with cold and warm caches. Edit a subject through MVC, then import another through the local Function. Measure time to visibility for each. Send 20 simultaneous requests after expiry and count database reads. Test request coalescing if several callers refill the same key.

**Proposed targets** — Reduce warm-cache SQL reads by at least 90% against workshop 5, improve p95 latency and expose committed changes within 30 seconds. Test a slow refill overlapping a write. Explain why expiry alone may miss the freshness target.

**Deliverable** — Report hit rate, p95, SQL reads and worst observed staleness. Recommend keeping, revising or removing the cache based on the measurements.

## 4. Architecting Distributed Systems at Scale

### Workshop 7 · Can a learner change servers mid-exam?

Read [Compose](../docker-compose.yml) and the Nginx configuration. Check for fixed container names and host ports before scaling. In a lab override, give two API instances distinct internal addresses and route both through Nginx. Log instance IDs.

**Lab** — Sign in on A, save on B, then stop A and resume on B. Test login cookies, session values, persisted answers and live score updates independently. Trace where authentication keys and SignalR connections live.

**Deliverable** — A deployment diagram and request log proving both instances served traffic. Explain which failures shared Redis sessions solve and how a missed live update can be recovered.

### Workshop 8 · Can instructors trust the dashboard?

Follow [the analytics worker](../ServicesClasseslibrary/WorkerServices/Analytics/AnalyticsWorker.cs). Create three attempts for one subject scoring 2/4, 3/4 and 1/2. The mean of attempt ratios is 58.33%. The pooled correct-answer rate is 60%.

**Lab** — Determine which metric the implementation exposes. Replay the second result, delay the third and compare the dashboard with a direct calculation over persisted scores.

**Deliverable** — A metric definition, reconciliation query and test showing whether replay changes the count. Specify a freshness target and a way to detect stale data.

## 5. Driving Reliability Through Fault Tolerance

### Workshop 9 · Can results survive a broker outage?

Trace [the orchestrator](../ServicesClasseslibrary/WorkerServices/InterfaceImplmentation/Examiner/AttemptEvaluationOrchestrator.cs) from persisted evaluation through result publication. Locate the durable pending marker and the code that clears it. Compare SQL polling with direct publication.

**Lab** — In an isolated Compose project, stop RabbitMQ, submit five attempts, check API availability and inspect SQL. Restore the broker. Inject a failure after publish but before marking completion. Count deliveries and business effects separately.

**Deliverable** — A failure matrix for crashes before commit, after commit and after publish. Show how a stable event ID and consumer-side deduplication protect against replay. Explain the limits of in-memory deduplication across restarts.

### Workshop 10 · Capstone — run the deadline drill

Implement one reliability improvement from an earlier lab. For example, persist the ingestion request ID and result atomically, then race two identical requests. Run the following drill before and after the change.

1. Replay one import after a simulated lost reply. Configure an exam with a known answer key.
2. Submit 30 distinct attempts in one minute. Disconnect RabbitMQ for 20 seconds during submission and restart one API instance.
3. Restore service. Reconcile client receipts, SQL scores, visible results and analytics by attempt ID. Record any unexplained difference.

**Proposed targets** — One subject per logical import, 30 acknowledged attempts, 30 correct final scores, no duplicate analytics effects and all scores visible within 60 seconds of recovery. Report the 95th percentile submission latency separately. A 30-attempt drill cannot establish capacity for 3,000 learners.

**Review** — Present a five-minute demo, a before/after diagram, a reproducible test and a one-page decision record covering alternatives, cost and rollback. Identify one remaining failure mode and the signal that would reveal it.

| Assessment | Points |
| --- | ---: |
| Accurate code traces, diagrams and state ownership | 20 |
| Repeatable experiments and regression tests | 30 |
| Capacity calculations and measured recovery evidence | 20 |
| Implemented change, trade-offs and rollback | 20 |
| Demo and explanation of remaining risks | 10 |


