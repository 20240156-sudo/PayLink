# PayLink Phase 2 – Biller Integration and Reliability
## Part C: Biller Integrations

## 1. Scope and Responsibilities

Part C is responsible for the Biller Integration module in PayLink. Its purpose is to connect PayLink with external billers while keeping their different communication protocols and response formats separate from the rest of the application.

The assigned responsibilities include:

- Implementing mock billers for ElectroCo, AquaCo, and TopUpNet.
- Implementing an adapter for each biller.
- Handling timeouts and retries.
- Handling asynchronous callbacks from TopUpNet.
- Applying the ElectroCo API v2 change.
- Addressing Hard Cases 2 and 6.
- Applying the Adapter, Factory, and Command design patterns.
- Providing tests, OpenAPI documentation, and evidence for the assigned module.

The implementation focuses on the biller integration layer. Payment lifecycle decisions, wallet operations, and funds management belong to the wider payment and wallet modules. Therefore, this report distinguishes between the behavior implemented and tested by Part C and the behavior that depends on integration with the other modules.

## 2. Biller Integrations

PayLink integrates with three mock billers. Each biller has a different communication style, so a separate adapter is used to provide a consistent interface to the rest of the application.

| Biller | Protocol / Format | Integration |
|---|---|---|
| ElectroCo | REST / JSON | ElectroCo adapter |
| AquaCo | HTTP with XML | AquaCo adapter |
| TopUpNet | REST / JSON with asynchronous callbacks | TopUpNet adapter and callback handler |

### 2.1 Adapter Responsibilities

Each adapter implements the common `IBillerAdapter` interface. This allows the application to interact with different billers through a consistent contract without depending directly on their individual request and response formats.

The adapters are:

- `ElectroCoAdapter.cs`: handles ElectroCo requests and responses.
- `AquaCoAdapter.cs`: handles XML communication with AquaCo.
- `TopUpNetAdapter.cs`: handles TopUpNet requests and status checks.

The mock biller services are implemented in `PayLink.MockBillers/`. They simulate successful responses and failure scenarios so the integration can be tested without depending on real external companies.

### 2.2 Timeout and Retry Handling

Biller requests are executed through the shared `BillerCall` helper. It applies a timeout to outgoing requests and handles unsuccessful communication.

When a request exceeds its configured timeout, the helper returns a timeout result rather than allowing the request to wait indefinitely. Caller cancellation is handled separately so that cancellation initiated by the application is not incorrectly treated as a biller timeout.

The retry mechanism is implemented using the Command pattern. `RequeryBillerCommand` represents a request to check the status of a payment again. The retry runner schedules re-query attempts according to the project's retry intervals.

This keeps retry execution separate from the individual biller adapters.

## 3. ElectroCo API v2 Migration

The project change request required ElectroCo to move to API v2. The new version changes request field names, changes the amount unit from pounds to piasters, and requires requests to be signed.

The adapter was updated to support the new contract without requiring changes to the other biller adapters.

### 3.1 Main Changes

The ElectroCo payment request now uses:

- `meter_no` for the meter number.
- `amount_piasters` for the payment amount.
- `payment_ref` for the payment reference.

The adapter converts the amount from pounds to piasters using decimal arithmetic and an explicit rounding rule.

Requests are signed using HMAC-SHA256 and sent with the `X-Signature` header. The status-check request also uses the signing mechanism.

The mock ElectroCo service validates the signature and supports different response modes, including refusal, slow response, and no response.

**Important contract note:** The assignment specifies the changes to field names, amount units, and request signing. The exact JSON structure, HMAC-SHA256 implementation, signature header, and signing details used in this project are the mock integration contract implemented by our team. They should not be interpreted as an official production ElectroCo API specification.

### 3.2 Exact Files Changed

The ElectroCo v2 migration was committed separately so the change can be identified in Git history.

Commit: `9a5c737` — `feat: migrate ElectroCo adapter to v2`

The seven files changed in this migration were:

1. `PayLink.API/Billers/ElectroCoAdapter.cs`
2. `PayLink.API/Billers/ElectroCoModule.cs`
3. `PayLink.API/appsettings.json`
4. `PayLink.MockBillers/ElectroCoMock.cs`
5. `PayLink.Tests/Billers/BillerFactoryTests.cs`
6. `PayLink.Tests/Billers/ElectroCoAdapterTests.cs`
7. `PayLink.Tests/Billers/ElectroCoAdapterTimeoutTests.cs`

A later formatting-only commit, `eb4787f`, updated the formatting of:

- `PayLink.API/Billers/ElectroCoAdapter.cs`
- `PayLink.Tests/Billers/ElectroCoAdapterTests.cs`

The migration was therefore isolated to the ElectroCo integration and its related configuration, mock service, and tests. AquaCo and TopUpNet adapter implementations did not need to be migrated.

## 4. Design Patterns

Three patterns are used in Part C: Adapter, Factory, and Command.

### 4.1 Adapter Pattern

The Adapter pattern allows the application to communicate with different billers through one common interface.

`IBillerAdapter` defines the operations expected from a biller adapter. Each concrete adapter translates those operations into the specific request format and protocol required by its biller.

This avoids placing biller-specific communication logic inside the payment application.

### 4.2 Factory Pattern

The Factory pattern is implemented through `BillerAdapterFactory`.

The factory receives registered `IBillerAdapter` instances through dependency injection and builds a lookup using each adapter's biller code. The lookup is case-insensitive, allowing the application to retrieve the correct adapter without manually checking each biller type.

`BillerRegistration` discovers implementations of `IBillerModule` and invokes their registration methods. The individual modules register their adapters and related services.

This design makes it easier to add another biller without changing the factory itself.

### 4.3 Command Pattern

The Command pattern is used for biller status re-query operations.

`RequeryBillerCommand` represents a retry request as an object. The retry runner executes these commands according to the configured retry schedule.

This separates the decision to retry from the actual execution of the status check.

A separate pattern note, `docs/part-c-pattern-note-adapter-factory.md`, explains the Adapter and Factory patterns and their implementation in more detail.

## 5. Important Hard Cases

Part C addresses Hard Cases 2 and 6 from the project brief.

### 5.1 Hard Case 2 – ElectroCo Takes 12 Seconds to Respond

**Required scenario:** ElectroCo takes longer than the allowed 10-second biller timeout. The payment must become Unknown, the customer must be informed that it is still processing, and the money must remain held.

**Part C implementation:**

The biller integration layer applies a timeout to outgoing requests. If ElectroCo does not respond within the configured timeout, `BillerCall.RunAsync` returns a timeout result.

The test `Pay_WhenBillerDoesNotAnswerInTime_ReturnsTimeout` verifies this behavior using a handler that does not respond before the timeout.

The separate test `Pay_WhenCallerCancels_DoesNotReportTimeout` verifies that caller cancellation is not incorrectly classified as a biller timeout.

**Boundary of responsibility:**

Part C verifies that the adapter layer detects and reports the timeout. The wider payment workflow must use that result to move the payment to Unknown, inform the customer, and keep the funds held. Those payment lifecycle and wallet actions are not implemented by the biller adapter itself.

### 5.2 Hard Case 6 – Duplicate TopUpNet Success Callback

**Required scenario:** TopUpNet sends the same successful callback twice. The payment must complete once, and the duplicate callback must be ignored and logged.

**Part C implementation:**

`TopUpNetCallbackHandler` validates incoming callbacks and checks whether the payment reference is known.

The callback log prevents the same callback from being processed more than once. If an identical callback has already been processed, the handler returns `IgnoredDuplicate` and logs the duplicate. If a conflicting callback is received, it is logged as a conflict for further investigation.

The automated test `DuplicateSuccessCallback_CompletesOnce_AndSecondIsIgnored` verifies that:

- The first callback is processed.
- The second identical callback is ignored.
- The final-result sink is called only once.
- The payment result is confirmed only once.

A concurrent-callback test also verifies that identical callbacks arriving at the same time are processed exactly once.

This covers the duplicate callback behavior required by Hard Case 6.

## 6. Testing and Coverage

The Part C implementation was tested using the project's .NET test suite.

The final recorded test run produced:

| Result | Count |
|---|---:|
| Total tests | 38 |
| Passed | 38 |
| Failed | 0 |
| Skipped | 0 |

The tests cover biller adapters, factory registration and selection, ElectroCo v2 request formatting and signing, timeout handling, and TopUpNet callback behavior.

### 6.1 Coverage Results

Coverage was collected using the XPlat Code Coverage collector and the generated Cobertura report.

The measured results were:

| Scope | Lines Covered | Total Lines | Coverage |
|---|---:|---:|---:|
| Overall API | 283 | 771 | 36.70% |
| Billers folder | 283 | 357 | 79.27% |

The relevant Part C module achieved **79.27% line coverage**, exceeding the assigned target of 70%.

The overall API coverage is lower because it includes files and modules outside Part C. It should not be confused with the coverage of the Billers folder.

### 6.2 ElectroCo Refusal Demonstration

The ElectroCo v2 mock service was configured in refusal mode. A signed payment request was sent directly to the mock endpoint:

`POST /v2/payments`

The request used the v2 JSON fields: `meter_no`, `amount_piasters`, and `payment_ref`.

The mock returned HTTP 200 OK with the following response:

```json
{
  "status": "REFUSED",
  "error_code": "EC-100",
  "message": "Invalid meter number"
}
```

This demonstrates that the mock accepts the signed v2 request and returns a structured refusal response.

The adapter's mapping of this response to `BillerResultStatus.Refused` is additionally verified by the automated test:

`Pay_WhenBillerRefuses_ReturnsRefusedWithCodeAndReason`

The live demonstration was performed directly against the mock biller endpoint. The adapter's response mapping was verified separately through its automated test; this should not be described as a complete end-to-end payment workflow demonstration.

## 7. OpenAPI Documentation

OpenAPI documentation was generated for the API and saved in:

`docs/openapi.json`

The Part C biller endpoints documented in the generated specification are:

| Method | Endpoint | Purpose |
|---|---|---|
| POST | `/api/billers/topupnet/callback` | Receives TopUpNet callbacks |
| GET | `/api/billers/{billerCode}/payments/{reference}/status` | Checks the status of a payment through the relevant biller adapter |

The generated OpenAPI document was checked to confirm that both endpoints were present with their expected HTTP methods.

## 8. Test-Driven Development Evidence

Git history provides evidence of the test-first development process for the ElectroCo timeout feature.

The relevant commits are:

| Commit | Purpose |
|---|---|
| `e8f5408` | Added the ElectroCo timeout test first |
| `6d64e72` | Implemented timeout handling to make the test pass |
| `7828206` | Refactored the shared timeout handling |

This demonstrates the Red–Green–Refactor process:

1. **Red:** The test was introduced to describe the expected timeout behavior.
2. **Green:** The implementation was added to satisfy the test.
3. **Refactor:** The shared timeout logic was cleaned up without changing the expected behavior.

## 9. Lessons Learned from AI-Assisted Development

1. AI-generated code and documentation must be checked against the actual project source. An explanation of a design pattern is not necessarily accurate until the implementation is inspected.

2. AI suggestions can introduce unnecessary complexity or assumptions about external API contracts. The final implementation must follow the assigned requirements and clearly distinguish mock contract decisions from official specifications.

3. Automated tests and coverage reports provide stronger evidence than simply relying on a successful build. Running the tests and inspecting the coverage output helped identify what was actually verified and what remained outside Part C's scope.

## 10. Limitations and Assumptions

The following points clarify the scope of the implementation and its evidence:

- The billers are mock services. Their behavior is used to test PayLink's integration logic without connecting to real external biller systems.
- ElectroCo v2 signing and request details follow the mock contract implemented by the team. They are not claimed to be an official production API specification.
- Hard Case 2 is verified at the biller timeout layer. The final payment state, customer notification, and funds-holding behavior depend on the wider payment and wallet workflow.
- The ElectroCo refusal demonstration verified the signed request and refusal response from the mock service. The adapter's refusal mapping was verified separately through an automated test.
- The reported 79.27% coverage applies to the Billers folder, not the entire API.
- The final test run recorded 38 passing tests with no failures or skipped tests.

## Conclusion

Part C implemented the biller integration layer for ElectroCo, AquaCo, and TopUpNet. The work includes individual adapters, mock biller services, timeout and retry handling, callback processing, the ElectroCo v2 migration, and the Adapter, Factory, and Command patterns.

The implementation addresses the assigned Hard Cases 2 and 6 at the biller integration level. The recorded test run passed all 38 tests, and the Billers folder achieved 79.27% line coverage.

The work also includes generated OpenAPI documentation, a separate Adapter and Factory pattern note, and Git history demonstrating test-driven development for timeout handling.

Together, these deliverables provide the biller integration functionality required from Part C while maintaining clear boundaries with the payment and wallet responsibilities of the wider PayLink system.