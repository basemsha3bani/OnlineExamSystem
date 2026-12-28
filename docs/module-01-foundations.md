# Module 1 · Understanding the Foundations of System Design

[Course overview](practical-system-design.md) · Two three-hour workshops

An instructor imports Physics with four chapters. Later, a learner starts a two-section Physics exam. The instructor sees “Send failed” even though Physics appears in the database. The learner sees “not enough questions” even though the bank contains hundreds. Can both reports be true?

Work through these incidents to learn how to turn a user goal into a contract, locate the code responsible for each decision and test whether the system keeps its promises. The incidents are teaching scenarios. Code references describe the current implementation.

## Workshop 1 · From a user goal to an HTTP contract

### 1. Requirements and scope

Start with the decision a user needs to make. After importing Physics, the instructor needs to know whether they can proceed to configure an exam or should retry. “Send an HTTP request” describes a mechanism and leaves that decision unresolved.

**Functional requirements** describe observable behavior. Write them as examples with an initial condition, action and expected result. These can become acceptance tests.

| Given | When | Then |
|---|---|---|
| A reachable Function and working SQL database | Submit `" Physics "` with 4 chapters | Save the trimmed name and return the assigned ID |
| A valid name | Submit 0 or 51 chapters directly to the Function | Return 400 before inserting a row |
| A completed insert whose reply was lost | Retry the same logical import | Proposed requirement — return the original ID without another insert |

**Non-functional requirements** describe qualities such as latency, availability and recoverability. Give each a workload, a measurement point and a threshold. The following are practice targets, with no benchmark implied.

| Quality | Example target | How to measure |
|---|---|---|
| Latency | At 5 imports/s for 10 minutes, p95 below 500 ms for successful imports | Time from client send to complete response. Sort durations and inspect the 95th percentile |
| Availability | At least 99.9% of those valid requests succeed within 2 seconds | Count errors and timeouts in the denominator. Track invalid inputs separately |
| Recovery | After a lost reply, a retry resolves to the same ID within 10 seconds | Simulate a lost response and compare both the ID and persisted row count |

At that rate, 5 × 600 = 3,000 requests. At least 2,997 must succeed within two seconds. A fast p95 can coexist with many failures if only successful calls are timed. Report both measures. A ten-minute lab describes that run alone.

**Constraints** are conditions the design must work within. For this exercise, keep the existing .NET client, HTTP Function and SQL Server. **Assumptions** are decisions that still need evidence. For example, two instructors might legitimately use the same subject name. Confirm that policy before making names unique. Keep question generation and grading outside the import operation.

### 2. System boundaries and responsibilities

A boundary is a place where ownership, representation or failure behavior changes. Trace the actual call paths. Each arrow below has a different meaning.

```text
Instructor → console agent ──HTTP JSON──→ Azure Function ──EF Core──→ SQL Server
                                              │
                                       StudySubject.Define

Instructor → MVC controller → StudySubjectsService → operations → SQL Server
                                      │
                             StudySubject.CheckDefinition
```

* [Agent](../src/OnlineExam.Agent/Program.cs) reads input, trims the name, checks the chapter range and posts JSON. This agent is a console client. Its process can stop independently of the Function.
* [Function](../src/OnlineExam.Functions/IngestStudySubjectFunction.cs) parses untrusted input, validates it, constructs a domain object, saves through EF Core and produces an HTTP response. A caller can bypass the console, which explains the second validation check.
* [Function startup](../src/OnlineExam.Functions/Program.cs) obtains the SQL connection from `SqlConnectionString`. Verify the database used by each host before assuming the MVC application will see the imported row.
* [MVC service](../OnlineExamSystem.Application/InterfaceImplmentation/DataModel/StudySubjectsService.cs) uses a different write path. When editing, it collects chapters referenced by questions and exam sections. An existing chapter 4 reference makes shrinking Physics to three chapters invalid.

**Design consequence.** A rule added only to the MVC service will never run in the Function. A shared domain method is a good home for a rule that must hold across both paths. Sharing domain code still leaves separate deployment, configuration and retry decisions.

### 3. API design

An API contract tells independently deployed callers what they can send, how to interpret success and what to do when the outcome is uncertain. The local default request is:

```http
POST /api/ingest/subject HTTP/1.1
Host: localhost:7071
Content-Type: application/json

{"subjectName":" Physics ","numberOfChapters":4}
```

An illustrative 200 response with a generated ID follows.

```json
{"id":42,"subjectName":"Physics","numberOfChapters":4,"status":"saved"}
```

The Function returns 400 for malformed JSON, blank names and out-of-range counts. The malformed JSON branch returns no explanatory body. The validation branch writes a message. The agent calls `EnsureSuccessStatusCode()` and prints its own input on success. It currently discards the returned ID. If the next step needs that ID, parse the response and display it. Add a test for a success response missing the ID.

The trigger uses `AuthorizationLevel.Anonymous`. That setting alone says nothing about upstream access controls. For a deployed instructor-only workflow, specify how the caller is identified and who can import before accepting writes.

### 4. Failure timing and idempotency

Imagine placing a breakpoint immediately after `SaveChangesAsync`. SQL has accepted the write. The Function has yet to send the response. If the client times out now, its failure message describes what it observed. It cannot establish whether the insert happened.

| Failure point | Database outcome | Safe next action |
|---|---|---|
| Agent rejects input locally | No HTTP call | Correct input |
| Function returns its validation error | No insert in this invocation | Correct input |
| Response lost after commit | Row exists | Reconcile using a stable request identifier if available |
| Client timeout with unknown server progress | Unknown | Avoid blindly repeating a create operation |

**Idempotency** means repeating the same logical operation has the same intended effect. The current Function adds a new entity on each valid invocation and has no request-ID lookup. A database constraint could still reject a repeat. Neither behavior guarantees replay of the original result.

**Proposed design.** Generate an import ID once in the client and retain it across retries. After establishing caller identity, enforce uniqueness on caller plus import ID in SQL. Store a fingerprint of normalized input and the resulting subject ID in the same transaction as the subject. If two requests race, let the unique constraint arbitrate, roll back the losing transaction and read the committed result. Matching input returns the saved ID. Changed input under the same key gets a proposed 409 conflict. Define how long replay records survive. Once deleted, they can no longer protect old retries.

### Lab 1 · Diagnose the import

**Local .NET 11 setup** — Use the SDK selected by the repository, current Azure Functions Core Tools v4 and Azurite for development storage. Keep the agent in local mode. The existing `--prod` URL points to the older deployment. Keep SQL credentials out of source control and deployment packages.

**Optional packaging exercise** — From the repository root in PowerShell run `./src/OnlineExam.Functions/Package-Function.ps1`. The script produces `src/OnlineExam.Functions/bin/OnlineExam.Functions-net11.zip` without contacting a deployment target. Inspect the archive for root-level `host.json`, the isolated worker configuration and the hidden `.azurefunctions` directory. The worker discovers the trigger at startup. Send an empty JSON object to the local POST endpoint and expect HTTP 400 before trying valid input.

**Cloud boundary** — The existing Linux Consumption plan cannot host .NET 11. A future [Flex Consumption migration](https://learn.microsoft.com/en-us/azure/azure-functions/functions-how-to-use-azure-function-app-settings?tabs=portal) requires a new app. Before enabling cloud writes, configure `SqlConnectionString` for the cloud database, verify SQL access and schema, protect the anonymous trigger and update the agent for the new endpoint and authentication.

Use the [lab setup](practical-system-design.md#prepare-a-lab-environment) and a disposable local database. Start the Function from the repository root with `dotnet run --project src/OnlineExam.Functions`. In another terminal at the repository root run `dotnet run --project src/OnlineExam.Agent` without the production flag.

1. Enter Physics and 4. Compare console output, HTTP response in the debugger and the saved row. Which identifier can the instructor see?
2. Enter 51. Predict whether the Function breakpoint fires. Then use the direct PowerShell request in the course overview with 51 to exercise server validation.
3. In a debugger, stop immediately after saving a valid request. Inspect the row separately. Resume and discard the reply. Replay the same JSON once. Record the real outcome, including any database error. This simulates missing information at the client.
4. Sketch a test sending the same proposed import ID twice concurrently. Assert one committed subject and the same returned ID. Change the second payload and explain why silently returning success would hide an error.

**Review answer.** The console rejects 51 before transmission. Direct HTTP reaches the Function. A successful insert and an unsuccessful client observation can coexist. Returning the generated ID helps when the response arrives. A durable request ID also helps when it disappears.

## Workshop 2 · Domain-driven design and exam correctness

### 5. Build a shared vocabulary

Domain-driven design starts with the distinctions instructors and learners care about. Ask an instructor what they mean by “change the exam.” Changing a reusable definition and changing a learner's active attempt have different consequences.

| Term | Meaning in this repository | Decision it owns |
|---|---|---|
| [StudySubject](../Domain/Aggregates/StudySubject.cs) | A named subject with a chapter range | Is chapter 4 valid for this subject? |
| [Exam](../Domain/Aggregates/Exam.cs) | Reusable definition with sections | Is the configuration ready for an attempt? |
| [ExamSections](../Domain/Entities/ExamSections.cs) | A named part of an exam | Which chapters and how many questions? |
| [ExamSectionRules](../Domain/Entities/ExamSectionRules.cs) | Difficulty allocation within a section | How many questions at this difficulty? |
| [ExamAttempt](examiner-module.md) | One learner's saved sitting | Which questions, answers and score belong to this sitting? |

An **entity** has an identity that survives edits. Renaming Physics leaves its ID intact. A **DTO** carries data across a boundary, such as a section configuration passed to a builder. An **aggregate** groups objects whose rules must be coordinated. Its **root** is the entry point responsible for that consistency. [Domain checks](../tests/DomainChecks/Program.cs) explicitly expect three roots, `StudySubject`, `Exam` and `ExamAttempt`. A section has an ID without being a separate root.

An **invariant** is a condition that must hold at a specified point. The timing matters. Making every draft immediately complete would prevent an instructor from entering rules one at a time.

### 6. Decide where and when to enforce a rule

Suppose a section needs five questions. The instructor adds three easy questions, saves, then adds two hard questions.

| State | Allocation check | Ready to start? |
|---|---|---|
| 3 easy | Within the limit | No, two places remain |
| 3 easy + 2 hard | Exactly five | Yes, subject to valid chapters and sufficient eligible questions |
| 3 easy + 3 hard | Exceeds five | No |
| 3 easy + another easy rule for 2 | Duplicate difficulty | No, combine the counts |

`ExamSectionRules.CheckAllocation` checks positivity, uniqueness of difficulty and the upper bound. `ExamSections.ValidateForAttempt` additionally requires the exact total, unique valid chapters and a nonempty set of rules. `Exam.ValidateForAttempt` coordinates the sections. A valid configuration still needs a feasible selection from the bank.

**Code review exercise.** The agent and Function enforce 1–50 chapters. `StudySubject.ChangeNumberOfChapters` enforces positivity. Try to construct a subject with 51 chapters in a domain test. If 50 is an import limit, this difference is intentional. If it is a universal rule, enforce it in the domain and translate failures at each boundary. The implementation alone cannot settle that product decision.

### 7. Separate data access from business decisions

The [database builder](../OnlineExamSystem.InfraStructure/DataRepository/Builders/ExamAttemptQuestionBuilder.cs) loads the exam and subject, converts section DTOs, validates the configuration and retrieves candidate questions. The [domain service](../Domain/Services/ExamDomainService.cs) decides which questions can fill the requested places. The builder groups the result by section ID.

This split lets us test the allocation algorithm in memory and test SQL filtering separately. A SQL query might accidentally omit a valid candidate. A flawless algorithm cannot recover a question it never received.

**Worked example — overlapping chapters.** Two sections need one easy question each. Q1 belongs to chapter 1 and Q2 belongs to chapter 2.

| Section | Allowed chapters | Eligible IDs |
|---|---|---|
| A | 1, 2 | Q1, Q2 |
| B | 1 | Q1 |

Taking Q1 for A first strands B. Give B its only candidate and A gets Q2. Now remove Q2. Both sections individually have an eligible question, yet the exam cannot be filled without reusing Q1.

The service creates one slot per required question, builds candidate lists and tries the most constrained slots first. The `owners` dictionary maps each question ID to one slot. When a candidate is taken, recursive `Assign` tries to move its owner to another question. The visited set prevents a cycle during that search. This is a matching algorithm. It can repair an earlier choice before reporting `NotEnoughQuestionsException`.

### 8. Preserve the meaning of an attempt

Suppose Q1's correct option changes from B to C after a learner starts. Grading against the edited bank could penalize a learner who saw the earlier version. The [examiner design](examiner-module.md) describes a persisted snapshot containing the original questions, options and key. The learner-facing model must omit correctness. A snapshot costs storage but makes reconstruction straightforward. Versioned references can reduce duplication if every referenced version is retained and recoverable.

### Lab 2 · Prove the selection rules

**Baseline caveat.** The local domain run passed analytics and stopped at [EntityChecks](../tests/DomainChecks/EntityChecks.cs#L16) with `Public setter: OutboxMessage.Id`. This happens before the selection examples. Until that check is resolved, trace the cases below on paper or in the debugger and record them as predictions. The LocalDB command runs a separate project.

From the repository root run the executable checks.

```powershell
dotnet run --project tests/DomainChecks
dotnet run --project tests/DomainIntegrationChecks -- --localdb
```

The second command requires SQL Server LocalDB. [Database checks](../tests/DomainIntegrationChecks/ExamAttemptBuilderDatabaseChecks.cs) create a uniquely named test database and verify its destination before use.

1. Find `incomplete`, `insufficient` and `overlap` in the domain checks. Predict the result of each case before running it.
2. Reproduce the SQL fixture on paper. Two sections each require two easy and one hard question from chapter 1. The eligible pool contains four easy and two hard. Identify the six required slots.
3. Increase the first section to three easy and one hard. Why does the test expect a shortage even with an extra easy question in chapter 2?
4. Design a new case with six eligible IDs split into five easy and one hard. Write the expected exception and the smallest change that would make the original quotas feasible.

**Review answer.** An incomplete allocation fails readiness. A shortage of distinct candidates fails selection. Overlapping chapters can succeed through reassignment. Chapter 2 cannot fill a chapter 1 slot. Five easy and one hard leave the second hard slot empty. Adding one eligible hard question fixes the shortage without changing the exam.

## Design review

Submit one diagram showing both subject write paths, one measurable service target, a retry contract and a table assigning each exam rule to its owner. Defend three decisions aloud.

1. Which rule would break if a new client bypassed the console?
2. What evidence distinguishes a failed import from a lost response?
3. How can every section be valid while the whole exam is impossible to start?

Carry the last question into Module 2. Once an attempt exists, what happens when two tabs try to change it at the same time?

