# Performance test (NFR: 100 payments/second for 1 minute)

Script: `tests/load/payments.k6.js` (k6, constant arrival rate of 100 requests/s for 60 s, unique idempotency key per request).

## How to run
1. `docker compose up -d --build`
2. Create enough verified customers, top them up, and note a `SERVICE_ID` from `GET /api/catalog/services`.
3. Relax the daily-limit and velocity rules for the test run (configuration, not code) so the fraud rules do not reject the load.
4. Run the `docker run ... grafana/k6` command at the top of the script.

## Result (fill in after running — do not claim a number that was not measured)
| Item | Value |
|---|---|
| Date / commit | |
| Requests sent / achieved rate | |
| p95 latency | |
| Error rate | |
| Double charges / negative balances after the run | |
| Machine | |

If the target is not reached, write the measured number and the bottleneck in the final report instead.
