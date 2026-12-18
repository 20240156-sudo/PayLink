# State Pattern — Payment Lifecycle

## 1. Purpose of the Pattern

The State design pattern allows an object to change its behavior depending on its current state.

In PayLink, a payment moves through different statuses during its lifecycle. For example, a payment may start as `Initiated`, move to `FundsHeld`, then `SentToBiller`, and finally become `Completed` or `Failed`.

Each status has different rules about which status can come next.

The State pattern helps enforce these rules by giving each payment status its own state class. Instead of placing all transition rules inside one large conditional statement, each state class decides which transitions it allows.

## 2. Problem Before Refactoring

A payment in PayLink moves through a defined lifecycle. Each payment status has specific rules about which status can follow it.

For example, a payment in the `Failed` state may move to `Refunded`, but a payment in the `Completed` state must not move to another status. Similarly, an `Unknown` payment may later be resolved when the biller provides a delayed response.

The main challenge is enforcing these transition rules consistently.

Without the State pattern, all transition rules could be placed inside the `Payment` class using a large `switch` statement or multiple `if/else` conditions. As the number of payment states and transition rules grows, this approach makes the class harder to maintain and increases the risk of incorrect transitions.

The State pattern addresses this problem by representing each payment status as a separate class. Each state class controls which transitions are allowed from that state and rejects invalid transitions.

**Illustrative example of the approach being avoided:**

```csharp
public void TransitionTo(PaymentStatus newStatus)
{
    if (Status == PaymentStatus.Failed &&
        newStatus != PaymentStatus.Refunded)
    {
        throw new InvalidOperationException();
    }

    if (Status == PaymentStatus.Completed)
    {
        throw new InvalidOperationException();
    }

    // Additional conditions for other states...
}
```

This is an illustrative example of a possible implementation without the State pattern, not the original code from the repository.

## 3. State Pattern Implementation

The implementation is located in:

- `PayLink.API/PaymentCore/Domain/PaymentStates.cs`
- `PayLink.API/PaymentCore/Domain/Payment.cs`

### Main components

| Component | Responsibility |
|---|---|
| `IPaymentState` | Defines the contract that every payment state must implement. |
| `InitiatedState` | Controls transitions from Initiated. |
| `FundsHeldState` | Controls transitions from FundsHeld. |
| `SentToBillerState` | Controls transitions from SentToBiller. |
| `UnknownState` | Allows a later biller result to resolve an Unknown payment. |
| `FailedState` | Allows a failed payment to become Refunded. |
| `CompletedState` | Represents a terminal state. |
| `RejectedState` | Represents a terminal state. |
| `RefundedState` | Represents a terminal state. |
| `Payment` | Stores the current state and delegates transition decisions to it. |

### How it works

The `IPaymentState` interface defines two members:

- `Status`: returns the status represented by the state object.
- `TransitionTo`: receives the requested next status and either returns the next state object or throws an exception.

The `Payment` class stores its current state in a private field:

```csharp
private IPaymentState _state;
```

Its public `Status` property reads the status from that state:

```csharp
public PaymentStatus Status => _state.Status;
```

When another status is requested, `Payment` delegates the decision to the current state:

```csharp
public void TransitionTo(PaymentStatus newStatus)
{
    _state = _state.TransitionTo(newStatus);
}
```

This means the Payment class does not need to contain all transition rules. Each state class is responsible for its own allowed transitions.

For example, `FailedState` allows only a transition to `RefundedState`. Any other requested transition throws an `InvalidOperationException`.

### Restoring a payment

The `Payment.Restore` method recreates a payment from its stored information and status.

The private `CreateState` method maps the saved `PaymentStatus` to the corresponding state class. This allows a payment loaded from storage to continue using the same transition rules.

## 4. Payment State Transitions

The following transitions are implemented in `PaymentStates.cs`.

| Current state | Allowed next state(s) |
|---|---|
| Initiated | FundsHeld, Rejected, Unknown |
| FundsHeld | SentToBiller |
| SentToBiller | Completed, Failed, Unknown |
| Unknown | Completed, Failed |
| Failed | Refunded |
| Completed | None |
| Rejected | None |
| Refunded | None |

### State diagram

```mermaid
stateDiagram-v2
    [*] --> Initiated
    Initiated --> FundsHeld
    Initiated --> Rejected
    Initiated --> Unknown: Exceptional wallet hold outcome

    FundsHeld --> SentToBiller

    SentToBiller --> Completed
    SentToBiller --> Failed
    SentToBiller --> Unknown

    Unknown --> Completed: Late biller result
    Unknown --> Failed: Late biller result

    Failed --> Refunded

    Completed --> [*]
    Rejected --> [*]
    Refunded --> [*]
```

**Important distinction:** `Initiated → Unknown` is an exceptional recovery transition implemented by PayLink. It is not part of the ordinary payment lifecycle described in the assignment's section 2.5. It exists to handle an uncertain wallet hold outcome safely.

An `Unknown` payment cannot transition directly to `Refunded`. It must first be resolved to a definite result. This avoids refunding a payment when the external biller may actually have received it.

## 5. Why the Exceptional Unknown State Is Needed

The payment orchestrator handles a situation in which the wallet hold operation throws an exception.

The operation may have succeeded in the wallet service even though PayLink did not receive its response. Therefore, PayLink cannot safely assume that the funds were not held.

In this situation, the orchestrator:

1. Changes the payment status to `Unknown`.
2. Saves the critical payment state.
3. Returns an unsuccessful result indicating that reconciliation is required.
4. Does not release or settle the funds at that point.

This behavior is covered by:

`PayLink.Tests/PaymentCore/Application/PaymentOrchestratorTests.cs`

The test `WalletHoldThrows_ShouldBecomeUnknown` verifies that:

- The operation does not report success.
- The payment status becomes `Unknown`.
- Wallet release is not called.
- Wallet settlement is not called.

This is a recovery and safety mechanism, not an ordinary successful payment transition.

## 6. Testing

State transition tests are located in:

`PayLink.Tests/PaymentCore/Domain/PaymentTests.cs`

The tests cover:

| Test | What it verifies |
|---|---|
| `Initiated_Should_Allow_Valid_Transitions` | Initiated accepts the configured next states. |
| `Initiated_Should_Reject_Invalid_Transitions` | Invalid transitions from Initiated throw an exception. |
| `FundsHeld_Should_Transition_To_SentToBiller` | FundsHeld can move to SentToBiller. |
| `Unknown_Should_Allow_Late_Biller_Result` | Unknown can be resolved to Completed or Failed. |
| `Unknown_Should_Not_Allow_Refund_Directly` | Unknown cannot move directly to Refunded. |
| `Failed_Should_Allow_Refunded` | Failed can move to Refunded. |
| `Failed_Should_Reject_Invalid_Transition` | Failed cannot move directly to Completed. |
| `Completed_Should_Not_Allow_Another_Transition` | Completed is terminal. |

The orchestrator recovery test is located in:

`PayLink.Tests/PaymentCore/Application/PaymentOrchestratorTests.cs`

Its test `WalletHoldThrows_ShouldBecomeUnknown` checks the exceptional wallet hold scenario described above.

## 7. Benefits

- **Encapsulation:** Each state class owns its transition rules.
- **Consistency:** Invalid transitions are rejected through the current state object.
- **Maintainability:** Transition rules are separated instead of being placed in one large conditional method.
- **Extensibility:** New states can be introduced by implementing `IPaymentState` and updating the state restoration mapping.
- **Testability:** Each transition rule can be tested independently.

## 8. Limitations and Risks

- Each state requires its own class, which creates additional classes compared with a simple enum and switch statement.
- Adding a new status requires updating the state creation mapping in `Payment.CreateState`.
- The exceptional `Initiated → Unknown` transition extends the ordinary lifecycle in the assignment brief and should be explicitly justified in the final report.
- The State pattern enforces valid in-memory transitions, but it does not by itself guarantee that database updates, wallet operations, and external biller calls happen atomically.
- Recovery from an Unknown payment still depends on reconciliation and reliable external service information.

## 9. AI-Assisted Refactoring Record

**Status: Evidence still required.**

The current project prompt log does not contain a recorded State-pattern interaction. Therefore, this document does not claim that an AI tool generated or reviewed this implementation.

To complete the assignment's AI-assisted design pattern documentation requirement, the team must add the actual interaction used to review or refactor this implementation.

Record the following after performing that interaction:

- AI tool and model:
- Date:
- Original prompt:
- AI response:
- Suggestions accepted:
- Suggestions rejected or corrected:
- Reason for each decision:

Do not present a newly written prompt as an original historical prompt. If a new AI review is performed, record it as a new interaction.

## 10. Final Assessment

PayLink uses the State pattern to represent payment statuses as separate state objects. The `Payment` entity delegates transition decisions to its current state, and invalid transitions are rejected with exceptions.

The implementation supports the ordinary payment lifecycle and an additional exceptional transition to `Unknown` when an external wallet operation has an uncertain outcome.

The domain and orchestrator tests verify the key transition rules and the exceptional wallet hold behavior.

The technical implementation is documented here. The AI prompt, response, and critique evidence remains outstanding and must be completed honestly before submission.