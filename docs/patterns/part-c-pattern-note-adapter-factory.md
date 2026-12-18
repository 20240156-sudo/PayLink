# Part C – Adapter and Factory Design Patterns

## 1. Purpose

PayLink integrates with different billers, and each biller may use a different
communication format or payment process.

For example:
- ElectroCo uses REST and JSON.
- AquaCo uses an XML-based integration.
- TopUpNet uses REST and JSON, with an asynchronous callback to confirm the
  payment.

The payment-processing code should not need to understand the specific
communication details of every biller.

I used the Adapter and Factory patterns to keep biller-specific code separate
and make the integration easier to extend.

## 2. Adapter Pattern

### Problem

Each biller has its own API, request format, response format, and way of
confirming payments.

Without adapters, the payment-processing code would need to contain separate
logic for each biller. Adding or changing a biller could then affect other
parts of the application.

### Implementation

The project uses a common biller adapter contract, `IBillerAdapter`, defined
in `BillerContracts.cs`.

The contract provides the common operations needed by the application,
including:
- `BillerCode`
- `PayAsync(...)`
- `CheckStatusAsync(...)`

Each biller has its own implementation:

| Adapter | Responsibility |
|---|---|
| `ElectroCoAdapter` | Sends requests using ElectroCo's REST/JSON contract. |
| `AquaCoAdapter` | Handles AquaCo's XML-based communication. |
| `TopUpNetAdapter` | Sends TopUpNet requests and handles its asynchronous payment flow. |

Each adapter translates the application's common payment request into the
format required by its biller. It also converts the biller's response into
the result format understood by PayLink.

This keeps the biller-specific details inside the integration layer instead
of spreading them throughout the application.

### ElectroCo v2 change

The ElectroCo integration was updated to use the v2 API without changing the
common biller contract or requiring the other biller adapters to use
ElectroCo-specific fields.

The v2 implementation includes:
- The `v2/payments` endpoint.
- The updated request fields, including `meter_no`, `amount_piasters`,
  and `payment_ref`.
- Conversion from Egyptian pounds to piasters.
- Request signing using HMAC-SHA256 and the `X-Signature` header.
- A signed payment-status request.

The v2-specific request formatting, amount conversion, and signing are
handled inside the ElectroCo integration.

**Important:** The assignment specifies the field changes, conversion to
piasters, and request signing. The exact JSON field names, HMAC-SHA256
approach, and signature header are implementation choices used for the
project's mock integration, not a confirmed official ElectroCo API contract.

## 3. Factory Pattern

### Problem

The application needs to select the correct biller adapter when it receives
a biller code.

Putting adapter selection logic in payment-processing code would make that
code depend on the individual biller implementations.

### Implementation

`BillerAdapterFactory.cs` selects the appropriate registered
`IBillerAdapter` using its biller code. It receives the adapters through
dependency injection and stores them in a dictionary using
case-insensitive biller codes.

The modules implement the common `IBillerModule` contract. The available
modules are:
- `ElectroCoModule`
- `AquaCoModule`
- `TopUpNetModule`

`BillerRegistration.cs` discovers the module implementations by scanning
the assembly and calls each module's `Register` method. Those modules
register their adapters with dependency injection. The factory then
receives the registered adapters and selects the requested one.

This separates module registration from adapter selection.

The factory tests cover:
- Case-insensitive biller selection.
- Handling an unknown biller code.
- Using a newly added biller without changing the factory.
- Registration of all three biller modules.

### Adding another biller

The intended extension process is:

1. Create an adapter implementing `IBillerAdapter`.
2. Create a module implementing `IBillerModule`.
3. Register the new module through the existing registration mechanism.
4. Add the required configuration.
5. Add tests for the new adapter and its registration.

The factory does not need a new biller-specific conditional for every
additional integration.

## 4. Relationship with the Command Pattern

The retry mechanism is related to the Command Pattern.

`RequeryBillerCommand` represents a request to check the status of a payment
whose result is still unknown. `UnknownPaymentRetryRunner` runs the retry
process, using the configured retry delays of 1, 5, and 15 minutes.

This is separate from the Adapter and Factory responsibilities:
- The Adapter communicates with the biller.
- The Factory selects the appropriate biller integration.
- The retry command represents the status re-query operation.

## 5. Main classes and files

| File | Responsibility |
|---|---|
| `BillerContracts.cs` | Defines the common biller adapter contract and shared request/result types. |
| `IBillerModule.cs` | Defines the common biller module contract. |
| `BillerAdapterFactory.cs` | Selects the appropriate registered adapter by biller code. |
| `BillerRegistration.cs` | Registers the biller integration components. |
| `ElectroCoAdapter.cs` | Implements the ElectroCo integration, including v2-specific behavior. |
| `AquaCoAdapter.cs` | Implements the AquaCo integration. |
| `TopUpNetAdapter.cs` | Implements the TopUpNet integration. |
| `ElectroCoModule.cs` | Provides the ElectroCo module. |
| `AquaCoModule.cs` | Provides the AquaCo module. |
| `TopUpNetModule.cs` | Provides the TopUpNet module. |
| `RequeryBillerCommand.cs` | Represents the biller status re-query operation. |
| `UnknownPaymentRetryRunner.cs` | Runs retries for unresolved payments. |

## 6. Testing

The biller tests are located in `PayLink.Tests/Billers/`.

Relevant test files include:
- `BillerFactoryTests.cs`
- `ElectroCoAdapterTests.cs`
- `AquaCoAdapterTests.cs`
- `TopUpNetAdapterTests.cs`
- `ElectroCoAdapterTimeoutTests.cs`
- `RetryTests.cs`
- `TopUpNetCallbackHandlerTests.cs`

The tests check adapter behavior, biller selection, request formatting,
responses, timeout handling, retries, and callback processing.

In particular, the factory tests verify that a new biller can be made
available without changing the factory's selection logic.

## 7. Benefits and trade-offs

### Benefits

- Biller-specific API details stay inside their adapters.
- The application uses a common contract for different billers.
- Adding a biller does not require adding its selection logic to the factory.
- ElectroCo v2 changes remain isolated from AquaCo and TopUpNet.
- The design is easier to test because each adapter can be tested separately.

### Trade-offs and limitations

- Each new biller requires an adapter, module, configuration, and tests.
- The factory and module-registration mechanism add some structure that a
  very small application might not need.
- The current mock integrations do not prove compatibility with the
  billers' real production APIs.
- The exact ElectroCo v2 signing contract is based on the project's mock
  implementation and should be confirmed against an official API
  specification before production use.

## 8. Conclusion

The Adapter Pattern separates the communication details of each biller
from the rest of PayLink. The Factory Pattern selects the appropriate
integration without spreading biller-specific selection logic throughout
the application.

Together, these patterns support the requirement that new billers and
biller-specific API changes should remain isolated within the integration
layer.
