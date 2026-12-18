# Hard cases (brief section 2.7) → automated tests

| # | Situation | Test (project / file) | Test name |
|---|---|---|---|
| 1 | Same payment sent twice | PayLink.Tests / PaymentCore/Application/PaymentOrchestratorTests.cs | `SameIdempotencyKey_ShouldReturnOriginalPayment_WithoutDuplicateBillerCall` |
| 2 | ElectroCo answers after 12 s | PayLink.Tests / PaymentCore/Application/PaymentOrchestratorTests.cs; Billers/ElectroCoAdapterTimeoutTests.cs | `BillerTimeout_ShouldKeepFundsHeld_AndBecomeUnknown`; `Pay_WhenBillerDoesNotAnswerInTime_ReturnsTimeout` |
| 3 | AquaCo refuses with an error code | PayLink.Tests / Billers/AquaCoAdapterTests.cs; PaymentCore/Application/PaymentOrchestratorTests.cs | `Pay_WhenBillerRefusesWithCode_ReturnsRefusedWithClearReason`; `RefusedPayment_ShouldReleaseFunds_AndBecomeRefunded` |
| 4 | Two payments at once, balance covers one | PayLink.Wallet.Tests / EfWalletGatewayTests.cs | `ConcurrentHolds_NeverSpendMoreThanTheBalance` |
| 5 | SMS provider down | PayLink.Tests / Notifications/NotificationTests.cs | `SmsDown_IsRetriedThreeTimes_ThenUndelivered`; `PublishingPayment_DoesNotWaitForSms` |
| 6 | TopUpNet callback twice | PayLink.Tests / Billers/TopUpNetCallbackHandlerTests.cs | `DuplicateSuccessCallback_CompletesOnce_AndSecondIsIgnored`; `ConcurrentIdenticalCallbacks_ProcessExactlyOnce` |
| 7 | Settlement lists a payment PayLink has as Failed | PayLink.Tests / Reconciliation/ReconcilerTests.cs | `FailedPaymentInSettlementFile_IsFlagged` |
| 8 | New biller added | PayLink.Tests / Billers/BillerFactoryTests.cs | `NewBiller_IsUsableWithoutChangingFactory` |

## Honest gap on case 3
The two tests together cover "refusal with a clear reason" (adapter) and "hold released" (orchestrator), but no single test also asserts that the customer's failure SMS contains that reason. Add one orchestrator-level test that refuses with an AquaCo error code and asserts the published `PaymentFinished` event carries the reason, then link it here.
