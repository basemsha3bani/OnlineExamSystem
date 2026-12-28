# Workshop 4 · How fast must grading run?

**Goal** — Decide whether a second evaluator improves grading speed while preserving one correct result per submission. Hand in a backlog chart, a comparison of three trials, a worker recommendation and one timed request for Module 3.

Use this companion alongside [Module 2, page 3](02-Scalable-Architecture.docx). Steps 1 and 2 explain the model. Steps 3–7 collect evidence. Keep the model and measurements on separate charts.

## 1. Predict what happens at the deadline

Start with an empty queue. Each second, add arrivals, then subtract as many completions as capacity allows. Idle capacity cannot be saved for later.

| Scenario | Arrivals per second | Capacity per second | Queue at 60 s | Further time to empty |
|---|---:|---:|---:|---:|
| 3,000 evenly spread, one worker | 50 | 35 | 900 | 25.7 s |
| Same load, two workers | 50 | 56 | 0 | 0 s |
| 1,500 over 50 s, then 1,500 over 10 s, two workers | 30 then 150 | 56 | 940 | 16.8 s |

**Estimates only.** One worker accumulates (50 − 35) × 60 = 900 attempts. After arrivals stop, 900 ÷ 35 gives the drain time. Two workers deliver 56 ÷ 35 = 1.6× speedup, or 80% of ideal doubling. The six spare evaluations per second disappear during the burst. Its last ten seconds add (150 − 56) × 10 = 940 attempts.

### Build the forecast chart

In Excel, put **Seconds**, **One uniform**, **Two uniform**, **Two burst** in A1:D1. Enter zero in A2:D2. Enter these formulas in row 3 and fill down through row 92.

| Cell | Formula |
|---|---|
| A3 | `=A2+1` |
| B3 | `=MAX(0,B2+IF(A3<=60,50,0)-35)` |
| C3 | `=MAX(0,C2+IF(A3<=60,50,0)-56)` |
| D3 | `=MAX(0,D2+IF(A3<=50,30,IF(A3<=60,150,0))-56)` |

Select A1:D92 and insert an XY scatter chart with straight lines. Label the axes **Elapsed seconds** and **Pending attempts**. Title it **Estimated deadline backlog**. At second 60 the three lines should read 900, 0 and 940. The last queue to clear reaches zero at second 86.

## 2. Trace a grading pass

Open these files under [WorkerServices](../../ServicesClasseslibrary/WorkerServices/).

1. In `ExamEvaluation/JobExecuting/AttemptEvaluationWorker.cs`, follow the scoped call to `IExamAttemptEvaluator.EvaluateExamAttemptsAsync()`.
2. In `Messaging/BackgroundWorkerLoop.cs`, find `BrokerWorkerOptions`. Both evaluation interval and retry delay default to **5 seconds**. The first pass starts immediately. A successful pass taking two seconds puts the next start about seven seconds after the first. An exception escaping the pass triggers the retry delay. Check runtime options in the debugger for overrides.
3. In `InterfaceImplmentation/Examiner/AttemptEvaluationOrchestrator.cs`, follow the awaited `EvaluatePending` call. Individual errors can be logged by attempt ID without failing the entire pass.
4. Open `ExaminerAttemptBackgroundService.cs` and find `listSubmitted()`. Two workers can see overlapping candidate IDs. In `ExamAttemptOprations.Evaluate`, inspect the score update and the grading event written to the outbox. Count distinct receipts and check event effects separately.

## 3. Prepare a disposable lab

Use a local copy of the project with a disposable SQL Server database named **Workshop4Lab**. Restore a sanitized development backup with the current schema into that new database. Use isolated messaging and cache settings too. Verify the database name on the actual DbConext connection in the debugger before starting any grading. Stop if it points elsewhere.

From the repository root in PowerShell, check the SDK selected by global.json and build once.

```powershell
dotnet --version
dotnet build .\OnlineExamSystem\OnlineExamSystem.csproj
```

The SDK request is 11.0.101 with latestFeature roll-forward. Resolve build or connection errors before timing. In Startup.cs follow AddBackGroundServiceClasses to the worker registrations. Set a breakpoint in AttemptEvaluationWorker.RunAsync to confirm each process starts one evaluator. Disable breakpoints during timed runs.

**Prepare the answer key.** Use a two-question exam with one correct response and one blank. Submit once through the lab app, wait for scoring and record the attempt ID. Confirm CorrectQuestions = 1 and Score = 0.5. Stop the app. The [flow check](../../tests/ExaminerFlowChecks/Program.cs) illustrates this snapshot and its expected score. Its direct service calls differ from the current async worker path. Its temporary database is cleaned up on exit.

Start with no Submitted rows. Keep the known Scored row for all trials. The following shortcut copies its snapshot, bypassing HTTP submission and retaining the same user. It measures grading only. If your schema enforces unique users per exam, use 30 distinct lab accounts and submit the same answers instead.

## 4. Create 30 receipts and start the clock

Open one SQL query window connected to Workshop4Lab. Keep it open throughout the trial so the temporary receipt table survives. Prepare the query below with the real seed ID and a unique trial label. Use a fresh query connection for each trial.

```sql
SET XACT_ABORT ON;
IF DB_NAME() <> N'Workshop4Lab' THROW 50000, 'Wrong database', 1;
DECLARE @seed int = 123; -- replace with the verified scored ID
IF EXISTS (SELECT 1 FROM dbo.ExaminerAttempts WHERE Status = 'Submitted')
    THROW 50001, 'Drain previous work first', 1;
CREATE TABLE #Receipts (Id int PRIMARY KEY, SubmittedAt datetime2);
BEGIN TRAN;
DECLARE @start datetime2 = SYSUTCDATETIME();
INSERT dbo.ExaminerAttempts
    (ExamId, UserId, ExamTitle, SnapshotJson, Status, StartedAt, SubmittedAt, TotalQuestions)
OUTPUT inserted.Id, inserted.SubmittedAt INTO #Receipts
SELECT s.ExamId, s.UserId, N'Workshop4-A', s.SnapshotJson, 'Submitted',
       DATEADD(second,-30,@start), @start, s.TotalQuestions
FROM dbo.ExaminerAttempts s
CROSS JOIN (VALUES (1),(2),(3),(4),(5),(6)) a(i)
CROSS JOIN (VALUES (1),(2),(3),(4),(5)) b(i)
WHERE s.Id = @seed AND s.Status = 'Scored' AND s.TotalQuestions = 2
  AND s.CorrectQuestions = 1 AND s.Score = 0.5;
IF @@ROWCOUNT <> 30
BEGIN
    ROLLBACK;
    THROW 50002, 'Check the seed ID and expected answers', 1;
END;
COMMIT;
SELECT * FROM #Receipts ORDER BY Id;
```

Save the returned IDs immediately. The initial chart point is 30 pending at time zero. Count these as opening backlog, with zero later arrivals. Keep the same insert timing relative to a completed idle poll in each trial.

## 5. Run the three trials

Start the indicated processes **before** executing the insert. Run each command in a separate PowerShell window from the repository root. Verify both resolve the same disposable database. These commands launch the full host, so record any extra hosted services competing for resources.

```powershell
# Terminal 1
dotnet run --no-build --no-launch-profile --project .\OnlineExamSystem -- --urls http://127.0.0.1:5181
# Terminal 2 for B and C
dotnet run --no-build --no-launch-profile --project .\OnlineExamSystem -- --urls http://127.0.0.1:5182
```

| Trial | Procedure | Evidence |
|---|---|---|
| A | Start terminal 1. Insert A after an idle pass. | Baseline time to first and last score |
| B | Start both. Insert fresh B rows after warm-up. | Compare speed, overlapping IDs, errors and blocking |
| C | Start both. Insert fresh C rows. Stop terminal 2 near 15 completions, then restart it with the same command. | Record count at stop, restart time and final reconciliation |

For C, use Ctrl+C for a graceful stop and record when it actually exits. The current evaluation call may finish before shutdown. If 30 finish too fast, use a debugger breakpoint in worker 2 inside the loop and stop that debug process while work remains. Record forced termination separately. If both workers finish first, repeat with a temporary lab-only delay per item in both processes. Exclude that trial from speed comparisons and remove the delay afterward.

### Sample every five seconds

Run the following in the same SQL window immediately after insertion and every five seconds until empty. Save each result grid. Use the actual elapsed time. Continue for two more polls to detect changed scores or timestamps.

```sql
DECLARE @now datetime2 = SYSUTCDATETIME();
SELECT DATEDIFF_BIG(millisecond,r.SubmittedAt,@now)/1000.0 AS elapsed_s,
       r.Id, a.Status, a.Score, a.CorrectQuestions, a.EvaluatedAt,
       CASE WHEN a.Status='Submitted' THEN
         DATEDIFF_BIG(millisecond,r.SubmittedAt,@now)/1000.0 END AS pending_age_s,
       DATEDIFF_BIG(millisecond,r.SubmittedAt,a.EvaluatedAt)/1000.0 AS result_s
FROM #Receipts r LEFT JOIN dbo.ExaminerAttempts a ON a.Id=r.Id
ORDER BY r.Id;
```

For each sample, compare the set of Scored IDs with the prior set. Record only newly scored IDs. Count Submitted rows and take the largest pending age, using zero when empty. A missing row or unexpected status requires investigation. Check that application and database clocks agree in UTC before using result_s.

| Trial | Elapsed s | Arrivals | Newly scored IDs | New count | Pending | Oldest age s | Notes |
|---|---:|---:|---|---:|---:|---:|---|
| A | 0 | 0 | — | 0 | 30 | 0 | Opening batch |
| A | 5 | 0 | … | … | … | … | … |

**Worked example only** — If 18 finish by second 5, pending = 30 + 0 − 18 = 12. If the other 12 finish by second 10, pending = 12 + 0 − 12 = 0. Repeat this check for every interval. Plot elapsed seconds against pending for A, B and C as separate series. Mark the restart on C. Retain the raw IDs alongside the chart.

## 6. Decide whether the result is trustworthy

- Require 30 distinct recorded IDs, all Scored, each with one correct answer, score 0.5 and a non-null evaluation timestamp. Compare the last three grids for changes.
- Check both logs for repeated IDs, failed updates, deadlocks and retry messages. In SQL Server Activity Monitor inspect blocking sessions during B. Record what you actually saw. A second reader can increase lock waits and redundant reads.
- Inspect OutboxMessages for ExamGradedEvent payloads matching the receipt AttemptId values. Group by AttemptId and count distinct EventId values. If events are removed after publishing, capture consumer logs before the run. Investigate missing events, multiple event IDs or repeated downstream updates. A single score row alone cannot prove exactly-once delivery. Mark unavailable evidence as unverified.
- Compute **batch throughput** as 30 divided by the largest result_s for a complete run. If timestamps lack precision, use a stopwatch from insert to observed completion and state its resolution. A first empty sample at 5 s only establishes completion within 5 s. Avoid claiming exactly 6/s.
- Repeat A and B three times with fresh IDs if possible. Compare median rates, calculate B ÷ A and divide that speedup by two for efficiency. Report time to first score separately to reveal polling effects. A small batch cannot establish sustained capacity.

## 7. Write the recommendation

**Example based on estimates** — Test two evaluators for the uniform deadline. One leaves 900 pending, while two have six evaluations per second to spare. The burst still takes about 17 seconds to clear after the deadline. If the target were ten seconds, the last 1,500 attempts would need at least 1,500 ÷ 20 = 75 evaluations per second across the burst and drain period. Measure sustained throughput and database contention before choosing a larger pool.

Replace the example with your evidence. State the acceptable drain time, measured A and B rates, speedup, restart outcome and any duplicate effects. If correctness fails, resolve that failure before recommending scale-out. If both batches finish within one sample and precise timestamps are unavailable, report the comparison as inconclusive.

**Module 3 handoff** — In browser developer tools open Network, filter to Fetch/XHR and repeat the same results lookup five times under comparable load. Save the slowest request’s method, sanitized path, status, duration, waiting time and worker count. Record cache settings and whether grading was active. Omit cookies and student data.

Submit the two labeled charts, sample log, reconciliation evidence, recommendation and request timing. Stop both hosts, restore temporary lab settings and retain only sanitized evidence.
