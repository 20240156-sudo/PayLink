# PayLink Design Patterns Catalogue

> Evidence reviewed from the uploaded `PayLink-Code-Review.zip`. File paths below are repository-relative.
> This catalogue distinguishes implemented code from integration/configuration gaps. It does not claim that a class is wired into a live payment flow merely because the class exists.

## Summary

| Pattern | Implementation | Main evidence | Status |
|---|---|---|---|
| Adapter | `IBillerAdapter` with ElectroCo, AquaCo and TopUpNet adapters | `PayLink.API/Billers/BillerContracts.cs`; `*Adapter.cs` | Implemented in the Biller module; external contracts are explicitly placeholders |
| Factory | `BillerAdapterFactory`; `FeeEngineFactory` | `PayLink.API/Billers/BillerAdapterFactory.cs`; `PayLink.Wallet/Application/Fees.cs` | Implemented |
| Strategy | `IFeeStrategy` with Flat, Percentage and Tiered strategies | `PayLink.Wallet/Application/Fees.cs` | Implemented |
| Observer | `IPaymentEventPublisher` and `IPaymentObserver`; RabbitMQ and in-process observers | `PayLink.API/Notifications/Contracts.cs`, `PaymentEventPublisher.cs`, `RabbitMqNotifications.cs`, `NotificationQueue.cs` | Implemented as notification/event infrastructure; end-to-end Payment Core integration needs a wiring check |
| State | `IPaymentState` and concrete payment states held by `Payment` | `PayLink.API/PaymentCore/Domain/PaymentStates.cs`, `Payment.cs` | Implemented in the Payment domain model |

---

## 1. Adapter Pattern — Biller Integration

### Intent
Provide one stable interface to Payment Processing while hiding each biller's protocol, request format, response format and status mapping.

### Code evidence
- `PayLink.API/Billers/BillerContracts.cs`
  - `IBillerAdapter` defines `BillerCode`, `PayAsync(...)` and `CheckStatusAsync(...)`.
  - `BillerPaymentRequest` and `BillerResult` provide the common request/result model.
- Concrete adapters:
  - `PayLink.API/Billers/ElectroCoAdapter.cs` — JSON over HTTP (`v1/payments` and status endpoint).
  - `PayLink.API/Billers/AquaCoAdapter.cs` — XML/SOAP-style HTTP requests and XML response parsing.
  - `PayLink.API/Billers/TopUpNetAdapter.cs` — JSON HTTP request and asynchronous `Accepted`/final status mapping.
- `PayLink.Tests/Billers/` contains adapter-specific tests, including `ElectroCoAdapterTests.cs`, `AquaCoAdapterTests.cs` and `TopUpNetAdapterTests.cs`.

### How it works
The caller depends on `IBillerAdapter`, not on the concrete biller class. Each adapter translates the shared `BillerPaymentRequest` into the biller's wire format and maps its response to `BillerResultStatus` (`Confirmed`, `Accepted`, `Refused` or `Timeout`).

### Benefits
- Payment-side code is insulated from biller-specific protocols.
- A new biller can be added behind the same interface.
- Adapter-specific failures and response mapping can be tested independently.

### Limitations / accurate status
The source comments explicitly label the ElectroCo v1, AquaCo XML and TopUpNet contracts as team/mock placeholder contracts (assumption A-09), not confirmed official provider contracts. Therefore the pattern is implemented, but production contract compatibility is not established by these files.

---

## 2. Factory Pattern — Adapter and Fee Engine Creation

### A. BillerAdapterFactory

**Evidence:** `PayLink.API/Billers/BillerAdapterFactory.cs`

`BillerAdapterFactory` receives `IEnumerable<IBillerAdapter>`, indexes adapters by `BillerCode` using a case-insensitive dictionary, and exposes `For(string billerCode)`. Unknown codes throw `UnknownBillerException`.

**Tests:** `PayLink.Tests/Billers/BillerFactoryTests.cs` verifies case-insensitive lookup, unknown-biller failure, adding a new adapter without changing the factory, and registration of the three biller modules.

**Benefit:** selection logic is centralized; callers do not need a switch statement containing concrete adapter construction.

### B. FeeEngineFactory

**Evidence:** `PayLink.Wallet/Application/Fees.cs`

`FeeEngineFactory.Create(FeeOptions)` builds the default strategy, category-specific strategies and configured promotions. Its private `BuildStrategy(...)` selects `FlatFeeStrategy`, `PercentageFeeStrategy` or `TieredFeeStrategy` based on configuration.

**Benefit:** fee-engine construction and configuration mapping are centralized rather than scattered through callers.

---

## 3. Strategy Pattern — Fee Calculation

**Evidence:** `PayLink.Wallet/Application/Fees.cs`

### Participants
- Strategy interface: `IFeeStrategy` with `Name` and `Calculate(decimal billAmount)`.
- Concrete strategies:
  - `FlatFeeStrategy` — returns a configured fixed fee.
  - `PercentageFeeStrategy` — calculates a percentage, rounds to two decimal places using `MidpointRounding.AwayFromZero`, then clamps to configured minimum and maximum.
  - `TieredFeeStrategy` — sorts configured bands and returns the fee for the first upper limit that contains the bill amount.
- Context: `FeeEngine`, which stores strategies by service category and uses a default strategy when no category-specific rule exists.
- Configuration-based construction: `FeeEngineFactory`.

### Runtime selection
`FeeEngine.Calculate(...)` first checks whether an active promotion applies to the biller. If so, it returns a zero fee with `"PROMOTION"` as the rule name. Otherwise it selects the category strategy or the default strategy and delegates calculation to it.

### Benefits
- Fee algorithms can vary without changing `FeeEngine`.
- New fee rules can be added as new `IFeeStrategy` implementations.
- Each algorithm can be tested independently.

### Caveat
The code documents tier boundary behavior: a bill exactly on a tier limit belongs to that lower band. Keep this behavior aligned with the assignment's fee requirements.

---

## 4. Observer Pattern — Payment Completion Notifications

### Participants and evidence
- Event data and contracts: `PayLink.API/Notifications/Contracts.cs`
  - `PaymentFinished`
  - `IPaymentEventPublisher`
  - `IPaymentObserver`
- Subject/publisher: `PayLink.API/Notifications/PaymentEventPublisher.cs`
  - Receives `IEnumerable<IPaymentObserver>`.
  - Calls `OnPaymentFinishedAsync(...)` for each observer.
  - Catches and logs observer exceptions so an observer failure does not propagate from the publisher.
- RabbitMQ observer: `PayLink.API/Notifications/RabbitMqNotifications.cs`
  - `RabbitMqPaymentObserver` publishes to `Queues.PaymentFinished`.
- In-process alternative: `PayLink.API/Notifications/NotificationQueue.cs`
  - `NotificationQueue` implements `IPaymentObserver` and writes events to a `Channel<PaymentFinished>`.
  - `NotificationWorker` reads the channel and dispatches notifications.
- Consumer: `NotificationConsumer` in `RabbitMqNotifications.cs` passes received events to `NotificationDispatcher`.
- Registration: `PayLink.API/Notifications/NotificationRegistration.cs` selects RabbitMQ observer/consumer when `Messaging:Enabled` is true; otherwise it registers the in-process queue/worker.
- `PayLink.Tests/Notifications/NotificationTests.cs` tests notification behavior.

### Benefits
- Payment event publication is separated from notification delivery.
- Multiple observers can react to the same event.
- Notification handling can be asynchronous.
- Observer exceptions are isolated by the publisher.

### Important integration qualification
`PaymentOrchestrator` accepts `IPaymentEventPublisher` and calls `_eventPublisher.PublishAsync(...)` in its payment flow (`PayLink.API/PaymentCore/Application/PaymentOrchestrator.cs`). However, the inspected `PayLink.API/Program.cs` explicitly says PaymentOrchestrator registration will follow after concrete Part B/C services are available and does not register it in the shown startup configuration. Thus the Observer components and the intended call site exist, but this ZIP does not establish that the complete Payment Core → publisher → RabbitMQ → consumer path is active through the running API.

Also, `LoggingSender` in `NotificationRegistration.cs` is a logging placeholder, not a real SMS or push provider. The in-process `NotificationQueue` comment explicitly says it is not durable. Do not describe these as production SMS/push delivery or durable in-process messaging.

---

## 5. State Pattern — Payment Lifecycle

### Participants
- Context: `PayLink.API/PaymentCore/Domain/Payment.cs`
  - `Payment` stores a private `IPaymentState _state`.
  - `Status` delegates to `_state.Status`.
  - `TransitionTo(...)` delegates validation and state replacement to the current state.
  - `Restore(...)` reconstructs a payment using `CreateState(...)`.
- State contract and concrete states: `PayLink.API/PaymentCore/Domain/PaymentStates.cs`
  - `IPaymentState`
  - `InitiatedState`
  - `FundsHeldState`
  - `SentToBillerState`
  - `UnknownState`
  - `FailedState`
  - `CompletedState`
  - `RejectedState`
  - `RefundedState`

### How it works
Each concrete state controls which next statuses are legal. For example:
- `InitiatedState` allows `FundsHeld`, `Rejected` or `Unknown`.
- `FundsHeldState` allows `SentToBiller`.
- `SentToBillerState` allows `Completed`, `Failed` or `Unknown`.
- `FailedState` allows `Refunded`.
- Terminal states such as `CompletedState`, `RejectedState` and `RefundedState` reject further transitions.

Invalid transitions throw `InvalidOperationException`.

### Benefits
- Transition rules are localized by current state.
- Invalid lifecycle changes are rejected explicitly.
- The `Payment` context does not need one large transition switch containing every current-state/next-state combination.

### Caveat
`IPaymentState` and the concrete states are `internal`, so they are implementation details of the API assembly rather than public contracts. The status restoration mapping in `Payment.CreateState(...)` must be kept synchronized with the concrete states.

---

## Critical assessment

1. The five patterns are represented in source code; this is stronger evidence than diagrams or documentation alone.
2. Adapter implementations use placeholder provider contracts. This is a provider-integration limitation, not an absence of the Adapter pattern.
3. Both Biller and Fee factories exist; identify their separate responsibilities rather than presenting them as one class.
4. Strategy is demonstrated by three interchangeable fee algorithms selected by configuration/category.
5. Observer infrastructure exists, but the startup registration gap means the full live payment-to-notification integration must not be claimed as verified.
6. State transitions are enforced by concrete state classes and are used by the `Payment` aggregate.

## Suggested evidence checklist for the report

- [ ] Include `BillerContracts.cs`, the three adapter classes and `BillerFactoryTests.cs` as Adapter/Factory evidence.
- [ ] Include `Fees.cs` and `FeeTests.cs` as Strategy/Factory evidence.
- [ ] Include `Contracts.cs`, `PaymentEventPublisher.cs`, `RabbitMqNotifications.cs`, `NotificationRegistration.cs` and `NotificationTests.cs` as Observer evidence.
- [ ] Include `Payment.cs` and `PaymentStates.cs` as State evidence.
- [ ] Before claiming end-to-end Observer integration, resolve/verify `PaymentOrchestrator` DI registration and the concrete Part B/C dependencies.
- [ ] Replace placeholder biller contracts only when the official provider specifications are available.

---

## Pattern → folder mapping (required by the brief)

| Pattern | Folders / files | Note |
|---|---|---|
| Adapter | `PayLink.API/Billers/` (`*Adapter.cs`, `BillerContracts.cs`) | `docs/part-c-pattern-note-adapter-factory.md` |
| Factory | `PayLink.API/Billers/BillerAdapterFactory.cs`; `PayLink.Wallet/Application/Fees.cs` (`FeeEngineFactory`) | `docs/part-c-pattern-note-adapter-factory.md` |
| Strategy | `PayLink.Wallet/Application/` | `docs/patterns/strategy.md` |
| Observer | `PayLink.API/Notifications/` | `docs/patterns/observer.md`, `docs/design/Observer-Pattern.md` |
| State | `PayLink.API/PaymentCore/Domain/` | `docs/patterns/state.md` |
| Command (extra) | `PayLink.API/Billers/RequeryBillerCommand.cs`, `IRetryCommand.cs` | |
| Chain of Responsibility (extra) | `PayLink.Wallet/Application/Fraud.cs` | |
