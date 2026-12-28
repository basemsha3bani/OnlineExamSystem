# Practical system design with OnlineExamSystem

Five modules, ten workshops, 30 planned hours. Each Word guide opens with theory. Pages 2 and 3 contain one workshop each. Run commands from the repository root against local test data. Cloud deployment is optional and outside the required path.

**Resume at Workshop 1 on page 2.** The agent and Function have already handled validation. Pause after the SQL commit and determine what a caller can safely do when the reply disappears.

## Progress checklist

- [ ] [01 Foundations](01-Foundations.docx) — 1. Draw the import sequence and specify how a replay should behave.
- [ ] 2. Prove whether overlapping sections can share a question bank. Save a valid fixture.
- [ ] [02 Scalable architecture](02-Scalable-Architecture.docx) — 3. Demonstrate that competing tabs cannot silently lose answers.
- [ ] 4. [Graph the grading backlog and justify a worker count](Workshop-04.md).
- [ ] [03 Caching](03-Caching.docx) — 5. Establish a repeatable latency and SQL baseline.
- [ ] 6. Keep or reject Redis caching using both speed and freshness.
- [ ] [04 Distributed systems](04-Distributed-Systems.docx) — 7. Prove failover with two instance IDs and one saved attempt.
- [ ] 8. Reconcile repeated and delayed events with the expected average.
- [ ] [05 Fault tolerance](05-Fault-Tolerance.docx) — 9. Identify what can be lost or repeated at each failure point.
- [ ] 10. Present a before-and-after deadline drill and a rollback plan.

## How to stay on track

Budget 20 minutes to predict, 30 to trace the code, 90 to experiment, 25 to compare alternatives and 15 to defend your choice. If a framework question does not change the decision, add it to the optional reading list and continue.

For each workshop, record your hypothesis, code version, test data, observations, decision, trade-off and remaining uncertainty. Mark a workshop complete once you can explain your decision from evidence. If a prerequisite fails, keep predictions separate from measurements.

## Lab prerequisites

Use the .NET SDK selected by global.json. Module 1 needs the local Function host, development storage and SQL. Module 2 adds MVC, Redis and LocalDB for the test harness. Module 3 needs a local HTTP test client. Module 4 adds a second MVC instance and Nginx. Module 5 needs an isolated RabbitMQ instance. Read docs/examiner-module.md before setting up a fresh examiner database.
