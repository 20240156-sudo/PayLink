# Person A – AI Lessons Learned

1. Matching interfaces is not integration: inspect the actual implementations, DTOs, return statuses, persistence behavior, and DI lifetimes before wiring services.
2. Financial uncertainty must remain explicit: never release funds or retry a biller Pay operation just because a request timed out; resolve the outcome through status checks and only mark Refunded after wallet release is confirmed.
3. Treat generated code as a proposal until verified: run restore, build, integration tests, migrations, runtime demos, and module-specific coverage; if the environment blocks execution, report that limitation instead of claiming success.
