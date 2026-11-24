# PayLink — Phase 1 Requirements Pack

> Markdown version generated from the revised 27-page `PayLink_Phase_1.pdf`.
> Page breaks are retained as headings for comparison with the PDF.

## Source page 1

PAYLINK
PHASE 1 — REQUIREMENTS PACK

## Source page 3

PayLink – Requirements Pack (Phase 1)
1. Problem Summary
PayLink is a bill-payment and wallet company operating in Egypt, in the same space as Fawry
and Vodafone Cash. People use its mobile app, or a nearby agent shop with a PayLink terminal,
to pay electricity, water, mobile top-up and internet bills without queuing at the biller's office.
Billers want to receive payments quickly and exactly once.
PayLink earns a small service fee on every payment and shares part of it with agents. Because it
also keeps customer money in wallets, any mistake such as a double charge, a charge for a
payment the biller never received, or a negative balance directly damages customer trust and
can bring regulatory trouble.
The project is the backend for this business. A payment moves through limit checks, a bill
inquiry, fee calculation, fraud checks, a hold on the customer's funds, a call to the biller,
confirmation, notification, and nightly reconciliation with the biller's settlement file. Every one of
these steps can fail, and the four billers behave differently: fast REST, slower XML,
asynchronous callbacks, and a daily batch file. The system must therefore be correct with
money, easy to extend with new billers, ready for peak-day load, and able to absorb a future
ElectroCo API change by touching only its integration.
Modules: Accounts and Wallet, Biller Catalog, Payment Processing, Biller Integration, Fees and
Commissions, Notifications, Fraud Checks, Reconciliation.

1.1 Purpose of This Document
This document defines the Phase 1 requirements baseline for the PayLink backend. It is
intended to give the product, development, testing and DevOps team one shared and testable
description of the system. It records what the system is expected to do, the quality levels it must
meet, the assumptions used where the project brief is not fully specific, and the items that still
require instructor confirmation.
The requirements are written so that they can be translated into implementation tasks and
automated tests. Each functional requirement is expressed as a user story followed by
observable Given / When / Then acceptance criteria. The acceptance criteria describe externally
visible behaviour rather than prescribing unnecessary implementation details.

1.2 Scope of Phase 1
Phase 1 establishes the requirements, design and delivery foundation. The team is expected to
produce the complete requirements pack, source versions of the design diagrams, a
containerized empty application and database, an initial continuous-integration workflow, and a
prompt log. The complete production-ready payment system is part of Phase 2; therefore, this
document defines the target behaviour without claiming that every feature is already
implemented in Phase 1.

## Source page 4

The minimum integration scope for the initial design includes ElectroCo, AquaCo and TopUpNet.
NetCo's batch integration is optional and is treated as an explicitly recorded assumption if the
team elects to include it.

1.3 Requirement Interpretation
• Functional requirements (FR): describe services, business operations, permissions and system
responses.
• Non-functional requirements (NFR): describe measurable quality attributes such as correctness,
performance, resilience, modifiability, auditability, testability and precision.
• Acceptance criteria: define conditions that can be checked manually or through automated tests.
• Priority: Must means essential for the required system scope; Should means important but may
be scheduled after Must requirements; Could means optional if time and project scope allow.
• Ambiguity decisions: make explicit what the team has assumed and what still needs instructor
confirmation. An assumption is not presented as a confirmed fact from the brief.

2. Stakeholders

Stakeholder  Relationship  Interests
Customers Register, top up, inquire, pay from wallet Fast payment, never charged twice or for an
unreceived payment, clear status and failure reasons
Agents Pay on behalf of customers at a terminal,
earn 40% of the service fee
Correct commission, reliable terminal
Billers (ElectroCo, AquaCo,
TopUpNet, NetCo)
Issue bills, receive payments Fast and correct payment, unique references,
consistent settlement files
PayLink management Sponsor Correct money handling, extensibility, peak capacity,
fee revenue
Regulators External oversight Protection of customer funds, traceable money
handling
Admin Manages billers, services, fees, limits,
verification
Configuration changes without redeploy
Support employees Search payments, block accounts, review
reconciliation and refunds
Full payment history, clear difference reports
Engineering team Builds and deploys Testable, well-specified requirements
SMS / notification providers Send messages Retry logic that tolerates provider outages

3. Ambiguities and Decisions
Status values: Brief (stated in the project brief), Team Decision, Team Assumption (we
proceed unless corrected), Pending Instructor (question sent to instructor).

## Source page 5

ID Related FR Question Decision Status
A-01 FR-1 What identifies a
customer?
Name and mobile
number are required.
The mobile number is
the unique identifier. An
EGP wallet is created at
registration.
Team Assumption
A-02 FR-4 Top-up limits, failure
behaviour, agent wallet
debit on cash top-up?
Both methods are
simulated and create a
ledger entry. The agent
is recorded on the
entry. No limits and no
agent debit, since none
are specified. A failed
top-up creates no entry.
Team Assumption
A-03 FR-10 Who generates the
idempotency key, is it
mandatory, how long is
it kept?
The client generates it
and it is mandatory.
Same key with the
same request returns
the original result.
Same key with different
details is rejected as a
conflict. A missing key
is rejected. Retention is
24 hours.
Mandatory/ownership
from brief; retention
Pending Instructor
A-04 FR-11, FR-27 Can a Completed
payment be refunded
when Completed is
final?
The lifecycle in brief
§2.5 is unchanged. A
refund of a completed
payment is a separate
refund transaction with
its own ledger entries.
The original payment
stays Completed. The
state Refunded is used
only for Failed
payments whose hold
was released.
Pending Instructor
A-05 FR-27 Is the service fee
refunded with the
amount?
Yes, the full total
(amount plus fee) is
refunded.
Pending Instructor
A-06 FR-17, FR-27 What happens to agent
commission on refund?
A commission reversal
ledger entry deducts
the commission from
the agent's wallet.
Team Assumption
A-07 FR-13, FR-14 How long do we wait for
the TopUpNet callback
before Unknown?
The payment stays
SentToBiller after
"accepted". If no
callback arrives within
15 minutes it becomes
Unknown and follows
the normal re-query
rules. The 10-second
timeout applies only to
the initial request.
Pending Instructor

## Source page 6

ID Related FR Question Decision Status
A-08 FR-14 Late or duplicate
callbacks?
Accept a callback only if
it is a valid transition.
Ignore and log
duplicates. Flag
conflicting results for
Support. Unknown
references are rejected
and logged.
Team Assumption
A-09 FR-15 Exact biller contracts
(schemas, error codes,
auth, mock endpoints)?
Follow the instructors'
contracts. Missing
details are requested
before implementation.
Pending Instructor
A-10 FR-16, FR-31 Rounding and tier
boundary?
Exact decimal type, two
decimal places, half-up.
Exactly 200 EGP
belongs to the lower
internet tier (2 EGP).
Team Decision
A-11 FR-16, FR-32 Can several billers have
promotions? Overlaps?
Only one promotion
may be active at a time,
matching "one chosen
biller" in the brief. Each
has start and end
dates. Saving a
promotion that overlaps
an existing one is
rejected.
Team Decision
A-12 FR-2, FR-4, FR-6 Who can do what? Customers register and
use their own wallet.
Agents do cash top-ups
and agent payments.
Admins manage billers,
fees, limits, promotions
and verification
upgrades. Support
searches payments,
blocks accounts,
reviews reconciliation
and refunds.
Team Assumption
A-13 FR-30 Which statuses count
toward the daily limit?
Count FundsHeld,
SentToBiller, Unknown,
Completed. Exclude
Failed, Rejected,
Refunded. Each
payment is counted
once. A separate refund
of a Completed
payment does not
reduce the day's total.
Team Assumption
A-14 FR-30 Does the daily limit use
bill amount or amount
plus fee?
Bill amount only,
without the service fee.
Team Assumption
A-15 FR-30, FR-28 Time zone for daily
limits and reports?
Africa/Cairo, business
day midnight to
midnight.
Team Assumption

## Source page 7

ID Related FR Question Decision Status
A-16 FR-19 What counts toward the
velocity rule?
All new payment
attempts, including
rejected ones. Replays
of an idempotent
request (same key) are
not counted.
Team Assumption
A-17 FR-21 Payments already in
progress when an
account is blocked?
Blocking stops new
payments. Payments
already sent to the biller
continue their lifecycle.
Team Assumption
A-18 FR-23 Does the retry policy
cover push?
Yes. SMS and push
notifications are retried
up to 3 additional times
after the initial attempt,
then marked
Undelivered. Email is
excluded from Phase 1
unless the instructor
confirms otherwise.
Team Assumption
A-19 FR-26, FR-33 How are settlement
differences handled?
Differences are
reported for Support.
Payment status and
refunds are never
changed by a mismatch
alone. The exception is
an Unknown payment,
which is resolved by the
settlement result (found
as paid → Completed,
not found → Failed).
Brief
A-20 FR-15 How is NetCo handled? NetCo is optional. If
supported, funds are
held before batch
submission and stay
held until the result file
confirms completion or
failure.
Team Assumption (if
supported)
A-21 FR-17 Whose wallet is debited
in an agent payment?
The customer's wallet is
debited. The agent is
recorded on the
payment and earns
commission.
Team Assumption
A-22 FR-18 Is a payment record
created when the
amount is outside the
allowed range?
Yes. The payment is
created in Rejected
status with the reason,
so the attempt is
auditable and counted
by velocity.
Team Assumption
A-23 FR-6, FR-18 Service min/max versus
the global 5–10,000
range?
The effective range is
the intersection of both.
Team Decision

## Source page 8

ID Related FR Question Decision Status
A-24 FR-19, FR-21 Account status model? Active, Blocked
(manual by Support)
and
TemporarilyBlocked
(velocity, expires after
10 minutes). Velocity is
counted for the account
that initiates the
payment (customer or
agent).
Team Assumption
A-25 FR-34, FR-35 Authentication and
agent onboarding?
Mobile number plus
password/PIN gives a
token with a role. Admin
registers and activates
agents.
Team Assumption

4. Functional Requirements
Each requirement below follows a consistent user-story format. Acceptance criteria use Given /
When / Then conditions wherever applicable.
Accounts and Wallet

FR-1 – Customer Registration [Must]

User Story
As a new customer, I want to register so that I can use a PayLink wallet.
Acceptance Criteria
• Given an unregistered mobile number and valid data, when registration is submitted, then an
account with Basic level and a wallet with zero available and zero held balance is created.
• Given an already registered mobile number, when registration is submitted, then it is rejected with
a clear reason and no second account is created.
• Given missing or invalid data, when registration is submitted, then validation errors are returned
and no account is created.
Priority: Must

FR-2 – Upgrade to Verified [Should]

User Story

## Source page 9

As an admin, I want to upgrade a customer to Verified so that they get the higher daily limit.
Acceptance Criteria
• Given a Basic customer, when an admin upgrades them, then the level becomes Verified and the
30,000 EGP daily limit applies to subsequent payments.
• Given a non-admin user, when they try to upgrade, then the request is denied.
• Given an already Verified customer, when an upgrade is requested, then nothing changes and no
error is raised.
Priority: Should

FR-3 – View Balance and Transaction History [Must]

User Story
As a customer, I want to see my available and held balance and my history.
Acceptance Criteria
• Given a wallet, when viewed, then available and held balances are shown and each equals the
sum of the relevant ledger entries.
• Given past transactions, when history is requested, then entries are listed newest first with date,
type, amount and payment reference.
• Given two customers, when one requests history, then only their own entries are returned.
Priority: Must

FR-4 – Wallet Top-up [Must]

User Story
As a customer, I want to top up with a simulated card or agent cash.
Acceptance Criteria
• Given a valid simulated card and a positive amount, when the customer tops up, then the available
balance increases by exactly that amount through a ledger entry.
• Given a failing simulated card, when the top-up is attempted, then no ledger entry is created and a
clear reason is shown.
• Given a zero or negative amount, when a top-up is requested, then it is rejected.
• Given a simulated agent cash top-up, when it is recorded, then the customer's wallet is credited
and the agent is recorded on the entry.
Priority: Must

FR-5 – Ledger-Based Balances [Must]

## Source page 10

User Story
As a manager, I want every balance change recorded in a ledger so that money is traceable.
Acceptance Criteria
• Given any balance-changing operation (top-up, hold, release, final charge, fee, commission,
commission reversal, refund), when it completes, then at least one ledger entry exists with wallet,
amount, type, timestamp and reference.
• Given any wallet, when balances are calculated, then they equal the sum of its ledger entries.
• Given a needed correction, when it is made, then it is a new compensating entry and the original
entry is never edited or deleted.
Priority: Must

Biller Catalog

FR-6 – Manage Billers and Services [Must]

User Story
As an admin, I want to add, edit and disable billers and services without code changes.
Acceptance Criteria
• Given valid data, when the admin adds a biller or service, then it is stored with required input fields
and min/max amounts.
• Given an existing biller, when it is edited or disabled, then the change applies to new payments
only and payments in progress are unaffected.
• Given a disabled biller, when a customer tries to pay it, then the request is rejected with a clear
reason.
• Given a minimum amount greater than the maximum, when saved, then the request is rejected.
• Given a non-admin user, when they try to change the catalog, then access is denied.
• Given a service range, when payments are validated, then the effective range is the intersection of
the service range and the global 5–10,000 EGP range (see FR-18).
Priority: Must

FR-7 – View Billers and Required Fields [Must]

User Story
As a customer, I want to see billers and the fields each requires.
Acceptance Criteria
• Given active billers, when the catalog is opened, then each biller is listed with its services and
required input fields.

## Source page 11

• Given a disabled biller, when the catalog is displayed, then it is not shown.
Priority: Must

Payment Processing

FR-8 – Bill Inquiry with Fee and Total [Must]

User Story
As a customer, I want to see amount, fee and total before paying.
Acceptance Criteria
• Given an active biller with live inquiry and valid input, when an inquiry is run, then amount due, fee
and total are displayed.
• Given an unknown or invalid account, when an inquiry is made, then a clear error is shown and no
payment is created.
• Given the biller does not answer within its timeout, when an inquiry is made, then the customer is
told the bill cannot be retrieved and no money moves.
• Given a service without live inquiry (mobile top-up, NetCo internet), when the customer enters an
amount, then fee and total are displayed for that amount.
Priority: Must

FR-9 – Pay a Bill from the Wallet [Must]

User Story
As a customer, I want to pay a bill from my wallet.
Acceptance Criteria
• Given a valid inquiry and an available balance covering the total, when the customer confirms,
then a payment is created, the total is held and the request is sent to the biller.
• Given the biller confirms, when the result is processed, then the payment becomes Completed, the
hold becomes a final charge and the fee is credited to PayLink's fee-income ledger account.
• Given an available balance lower than the total, when the customer confirms, then the payment is
Rejected and no hold is made.
• Given an amount above the requested bill amount, when the customer confirms, then the payment
is rejected with a clear reason.
Priority: Must

FR-10 – Idempotent Payment Requests [Must]

## Source page 12

User Story
As a customer on a slow network, I want repeated requests to return the original result.
Acceptance Criteria
• Given a completed request with key K, when the same request arrives again, then the original
result is returned and no second payment or charge is created.
• Given a request with key K still in progress, when the same request arrives, then the current state
is returned and no duplicate is created.
• Given key K used for a different request, when it is sent again, then it is rejected as a conflict.
• Given a request without a key, when submitted, then it is rejected.
Priority: Must

FR-11 – Payment Life Cycle [Must]

User Story
As a manager, I want every payment in exactly one state and only permitted transitions.
Acceptance Criteria
• Given a payment in a state, when a permitted event occurs, then it moves to the next state in the
lifecycle table.
• Given a disallowed event, when attempted, then the transition is rejected, the state is unchanged
and the attempt is logged.
• Given a payment in Completed, Rejected or Refunded, when any event arrives, then no transition
occurs.
• Given a payment in Unknown, when processed, then it is never refunded automatically and only
moves to Completed or Failed.
• Given a completed payment refunded through an approved refund request, when the refund is
processed, then the payment stays Completed and the refund is recorded separately (A-04).
Priority: Must

FR-12 – Hold Funds Before Calling the Biller [Must]

User Story
As a customer, I want funds held before the biller is called and released on failure.
Acceptance Criteria
• Given a payment passing all checks, when the hold is made, then the total moves from available to
held before any request is sent to the biller.

## Source page 13

• Given a payment that becomes Failed, when the hold is released, then the total returns to
available balance and the payment becomes Refunded.
• Given two simultaneous payments from one wallet covering only one, when both are processed,
then exactly one succeeds, the other is Rejected and the balance never goes negative.
Priority: Must

Biller Integration

FR-13 – Timeout Becomes Unknown, with Retries [Must]

User Story
As a customer, I want a timed-out payment handled safely and re-checked.
Acceptance Criteria
• Given a live biller that does not answer within 10 seconds, when the timeout elapses, then the
payment becomes Unknown, the customer is told it is being processed and the money stays held.
• Given a payment in Unknown, when 1, 5 and 15 minutes have passed, then the biller is re-queried
at each time.
• Given a re-query showing the biller confirmed, then the payment becomes Completed. Given a
re-query showing the biller refused or has no record, then the payment becomes Failed and the
hold is released.
• Given all three re-queries unanswered, when retries are exhausted, then the payment stays
Unknown, funds stay held and it waits for reconciliation.
Priority: Must

FR-14 – Asynchronous Callbacks [Must]

User Story
As a system integrating with TopUpNet, I want to accept callbacks and ignore duplicates.
Acceptance Criteria
• Given a payment accepted by TopUpNet, when a "success" callback arrives, then the payment
becomes Completed.
• Given a payment accepted by TopUpNet, when a "failed" callback arrives, then the payment
becomes Failed and the hold is released.
• Given a second callback for the same payment, when it arrives, then it is ignored, nothing changes
and the duplicate is logged.
• Given a callback with an unknown payment reference, when it arrives, then it is rejected and
logged.

## Source page 14

• Given a payment in Unknown, when a valid callback arrives, then the payment moves to
Completed or Failed per the lifecycle table.
• Given a callback that conflicts with the recorded final result, when it arrives, then the state is
unchanged and the conflict is flagged for Support review.
Priority: Must

FR-15 – Multiple Billers with Different Formats [Must]

User Story
As a customer, I want to pay electricity, water and mobile top-up bills through the same payment
flow so that I can use PayLink without needing to understand the different technical protocols,
response times or error formats used by each biller.
Acceptance Criteria
• Given ElectroCo (REST/JSON, immediate confirmation), when a payment is made, then it
completes through the standard flow.
• Given AquaCo (XML, 2–4 seconds, own error codes), when it refuses a payment, then the
payment becomes Failed and the customer receives a clear reason.
• Given TopUpNet replies "accepted", then the payment becomes Completed or Failed only when
the callback arrives.
• Given one biller is unavailable, when a customer pays a different biller, then that payment is
unaffected.
• Given a new biller, when integrated, then only its integration and configuration are added.
Priority: Must

Fees and Commissions

FR-16 – Fee Calculation [Must]

User Story
As a manager, I want fees calculated by the business rules, including promotions.
Acceptance Criteria
• Given an electricity or water payment, then the fee is a fixed 2.50 EGP.
• Given a mobile top-up, then the fee is 1.5% of the bill amount, rounded half-up to two decimal
places, with a minimum final fee of 1.00 EGP. For example, a 33.33 EGP top-up has a final fee of
1.00 EGP, while a 100.37 EGP top-up has a fee of 1.51 EGP.
• Given an internet payment of 200 EGP or less, then the fee is 2 EGP. Given above 200 EGP, then
4 EGP.

## Source page 15

• Given a promotion for the chosen biller, when a payment is made within its dates, then the fee is 0
EGP.
• Given a payment outside the promotion dates, then the normal fee applies.
• Given fee values and promotion dates, when read by the system, then they come from
configuration, not code.
• Given any fee calculation, then exact decimal types are used, never floating point.
• Given a percentage fee with more than two decimal places, then it is rounded to two places using
half-up.
Priority: Must

FR-17 – Agent Payment and Commission [Should]

User Story
As an agent, I want to pay bills on behalf of customers and earn commission.
Acceptance Criteria
• Given an active registered agent, when the agent completes a payment for a customer, then the
customer's wallet is debited and the agent is recorded on the payment.
• Given the payment reaches Completed (including later from Unknown), when commission is
calculated, then 40% of the service fee, rounded half-up to two decimals, is credited to the agent's
wallet.
• Given the fee is 0 (promotion), then the commission is 0.
• Given the payment fails or is rejected, then no commission is credited.
Priority: Should

FR-31 – Fee Calculation Rules and Rounding (refines FR-16) [Must]

User Story
As a customer, I want the exact fee shown before I confirm.
Acceptance Criteria
• Given a mobile top-up of 33.33 EGP, when the fee is calculated, then 1.5% is first calculated as
0.49995 EGP and rounded half-up to 0.50 EGP; because the minimum mobile fee is 1.00 EGP,
the final fee charged is 1.00 EGP.
• Given a mobile top-up of 50.00 EGP, then 1.5% equals 0.75 EGP and the minimum fee applies, so
the final fee is 1.00 EGP.
• Given an internet bill of exactly 200.00 EGP, then it belongs to the lower pricing tier and the fee is
2.00 EGP. Given an internet bill above 200.00 EGP, then the fee is 4.00 EGP.

## Source page 16

• Given any fee, when the inquiry or payment is shown, then the total equals the bill amount plus the
applicable service fee, using exact decimal arithmetic and two decimal places.
Priority: Must

FR-32 – Promotional Fee Configuration [Should]

User Story
As an admin, I want to configure a promotional period for one biller so that its fee is waived.
Acceptance Criteria
• Given an admin configures a promotion with start and end dates for a biller, when a customer
makes an eligible payment in that period, then the fee is 0.
• Given a payment outside the promotion period, then the normal fee applies.
• Given a promotion for one biller, when a customer pays another biller, then that biller's normal fee
applies.
• Given an active or overlapping promotion already exists, when the admin saves another promotion
that overlaps it, then the save is rejected with a clear reason (A-11).
Priority: Should

Fraud Checks

FR-18 – Single Payment Amount Limits [Must]

User Story
As a customer, I want out-of-range payments rejected with a clear reason.
Acceptance Criteria
• Given an amount below 5 EGP, then the payment is Rejected with a reason stating the minimum.
• Given an amount above 10,000 EGP, then it is Rejected with a reason stating the maximum.
• Given an amount outside the service's own min/max, then it is Rejected with the corresponding
reason.
• Given an amount within the effective range, then it proceeds to the fraud checks (FR-19, FR-29,
FR-30).
• Given a rejection, then a Rejected payment record is created so the attempt is auditable.
Priority: Must

FR-19 – Payment Velocity Check [Should]

## Source page 17

User Story
As a system administrator, I want to detect rapid payment activity.
Acceptance Criteria
• Given an account submits a sixth new payment attempt within a rolling 60-second window
(including attempts that are later rejected but excluding idempotent replays), then the account is
temporarily blocked for 10 minutes and the sixth attempt is rejected.
• Given a temporarily blocked account, when a payment is attempted, then it is rejected.
• Given the 10 minutes end, when a payment is attempted, then it proceeds to normal validation.
Priority: Should

FR-29 – Blocked Account Fraud Check [Must]

User Story
As a system administrator, I want blocked accounts checked before processing.
Acceptance Criteria
• Given an account that is Blocked or TemporarilyBlocked, when a payment is initiated, then it is
rejected.
• Given an Active account, then the request proceeds to the remaining fraud checks.
Priority: Must

FR-30 – Daily Payment Limit Fraud Check [Must]

User Story
As a system administrator, I want daily totals per customer enforced.
Acceptance Criteria
• Given a Basic customer with a 5,000 EGP daily limit, when a payment would exceed the remaining
limit, then it is rejected. The limit check and reservation must be atomic so concurrent requests
cannot both consume the same remaining allowance.
• Given a Verified customer with a 30,000 EGP daily limit, when a payment would exceed the
remaining limit, then it is rejected. The limit check and reservation must be atomic so concurrent
requests cannot both consume the same remaining allowance.
• Given a payment within the remaining limit, then it proceeds to the next step.
• Given a payment in Failed, Rejected or Refunded status, then its amount is not counted.
• Given a payment in FundsHeld, SentToBiller, Unknown or Completed status, then its amount is
counted once.

## Source page 18

• Given the daily total is calculated, then it uses the bill amount without the fee and the Africa/Cairo
business day (A-14, A-15).
Priority: Must

Support and Administration

FR-20 – Payment Search and History [Must]

User Story
As a support employee, I want to search a payment by reference and see its full history.
Acceptance Criteria
• Given a valid payment reference, when an authorized Support employee searches for it, then the
matching payment is displayed with its current status and reference details.
• Given the payment exists, when opened, then its status and full history are displayed.
• Given no match, then an appropriate message is displayed.
Priority: Must

FR-21 – Account Blocking and Unblocking [Should]

User Story
As a support employee, I want to block and unblock accounts.
Acceptance Criteria
• Given an active account, when Support blocks it, then its status becomes Blocked.
• Given a Blocked account, when Support unblocks it, then it becomes Active.
• Given an account is blocked, then payments already sent to the biller continue their normal
lifecycle (A-17). The rejection of new payments is specified in FR-29.
Priority: Should

FR-24 – Dynamic Fee and Limit Configuration [Should]

User Story
As an admin, I want to change fees and limits without redeploying.
Acceptance Criteria
• Given permission, when the admin updates a service fee, then the new value is saved.
• Given an updated payment limit, then subsequent validations use it.

## Source page 19

• Given an invalid value, when saved, then it is rejected with an error.
Priority: Should

FR-25 – Audit Logging [Must]

User Story
As a system administrator, I want every money movement and admin action audited.
Acceptance Criteria
• Given a money movement (including top-up, hold, release, final charge, fee credit, commission,
commission reversal or refund), when processed, then at least one corresponding audit record is
created with who performed it, when it occurred and why it occurred. One operation may create
multiple ledger entries and audit records; the audit record count is not required to equal the
ledger-entry count.
• Given an administrative action, when completed, then it is recorded in the audit log.
• Given an audit record, when an authorized employee reviews it, then the recorded information is
displayed.
Priority: Must

FR-27 – Refund Request [Could]

User Story
As a customer, I want to request a refund for a completed payment.
Acceptance Criteria
• Given a Completed payment, when the customer submits a refund request, then it is recorded for
review.
• Given a pending request, when authorized Support approves it, then a separate refund transaction
returns amount plus fee to the customer's wallet, the original payment stays Completed, and any
agent commission is reversed.
• Given a request is rejected, then the decision is recorded and the customer is informed.
Priority: Could

FR-28 – Daily Payment Statistics [Could]

User Story
As an admin, I want daily statistics.

## Source page 20

Acceptance Criteria
• Given payments recorded during the day, when opened, then the total number of payments is
shown.
• Given fees and commissions recorded, then total fees earned and commissions paid are shown.
• Given failures, then the number of failures per biller is shown.
Priority: Could

Notifications

FR-22 – Payment Notifications [Must]

User Story
As a customer, I want SMS and push notifications on success or failure.
Acceptance Criteria
• Given a payment becomes Completed, then an SMS and a push notification are sent.
• Given a payment becomes Failed, then an SMS and a push notification explaining the failure are
sent.
• Given a payment is Unknown, then it is not reported as completed.
• Given the SMS provider is down, when a payment completes, then the payment remains
Completed and the notification is retried (FR-23).
Priority: Must

FR-23 – Notification Retry Mechanism [Should]

User Story
As a system administrator, I want failed notifications retried.
Acceptance Criteria
• Given an SMS or push notification fails on its initial delivery attempt, then the system performs up
to 3 additional retry attempts. Delivery retries stop immediately once successful delivery is
confirmed.
• Given an SMS or push notification still fails after the 3 additional retries, then its delivery status is
marked Undelivered. This notification failure must not change the underlying payment status.
• Given delivery is confirmed, then retrying stops.
Priority: Should

Reconciliation

## Source page 21

FR-26 – Daily Reconciliation Report [Should]

User Story
As a support employee, I want a daily reconciliation report from the settlement file.
Acceptance Criteria
• Given a settlement file, when reconciliation runs, then its records are compared with PayLink's
payments.
• Given reconciliation finishes, then the report includes date, total records, matching records and
differences.
• Given differences exist, then they are included for Support review.
Priority: Should

FR-33 – Settlement Difference Detection [Should]

User Story
As a support employee, I want missing or inconsistent payments identified.
Acceptance Criteria
• Given a payment is in the settlement file but Failed in PayLink, then it is flagged for review without
changing status or issuing a refund.
• Given a payment is in the settlement file but unknown to PayLink, then it is flagged as a difference.
• Given amount or status differs, then the mismatch is reported.
• Given a payment is Completed in PayLink but missing from the settlement file, then it is flagged as
a difference.
• Given an Unknown payment is found as paid in the settlement file, then it becomes Completed.
Given it is not found, then it becomes Failed and the hold is released.
Priority: Should

Access (new)

FR-34 – Authentication and Roles [Must]

User Story
As a user, I want to log in so that the system identifies me and my permissions.

## Source page 22

Acceptance Criteria
• Given valid mobile number and password/PIN credentials, when a user logs in, then the system
verifies the credentials and issues an authentication token containing the user's role (Customer,
Agent, Admin or Support). Passwords/PINs must be stored using a secure one-way
password-hashing mechanism and must never be stored as plain text.
• Given invalid credentials, then login is rejected.
• Given a user calls an endpoint outside their role, then access is denied.
Priority: Must

FR-35 – Agent Registration and Activation [Should]

User Story
As an admin, I want to register and activate agents.
Acceptance Criteria
• Given valid agent data, when an admin registers an agent, then an agent account and wallet are
created in Active status.
• Given a deactivated agent, when they attempt an agent payment, then it is rejected.
• Given a non-admin user, when they try to register an agent, then access is denied.
• Each customer has an EGP wallet. The wallet exposes separate available and held balances.
• A payment must reserve the full payable total (bill amount plus service fee) before the biller is
called.
• A failed payment releases the hold. A successful payment converts the hold into the final debit.
• A wallet balance must never become negative, including when two or more requests arrive
concurrently.
• Every financial movement is represented by immutable ledger entries. Corrections are made
through compensating entries; historical entries are not edited or deleted.
• Monetary values use an exact decimal representation. Binary floating-point types such as float
and double must not be used for money.
Verification and limits
• Basic customers have a daily payment limit of 5,000 EGP.
• Verified customers have a daily payment limit of 30,000 EGP.
• The global single-payment range is 5.00–10,000.00 EGP.
• Each biller service may define its own minimum and maximum. The effective allowed range is the
intersection of the global range and the service-specific range.
• The daily limit is calculated using the bill amount only; the service fee is excluded.
• The business day is measured using the Africa/Cairo time zone, from local midnight to the next
local midnight.

## Source page 23

• FundsHeld, SentToBiller, Unknown and Completed payments count once toward the daily limit.
Failed, Rejected and Refunded payments do not count.
Fees and commissions
• Electricity and water payments have a fixed service fee of 2.50 EGP.
• Mobile top-ups have a fee of 1.5% of the bill amount, rounded half-up to two decimal places, with a
minimum final fee of 1.00 EGP.
• Internet payments of 200.00 EGP or less have a fee of 2.00 EGP. Amounts above 200.00 EGP
have a fee of 4.00 EGP.
• A valid promotion for the selected biller during its configured period makes the service fee zero.
• An agent earns 40% of the service fee when the associated payment reaches Completed. A
zero-fee promotional payment creates zero commission.
• A refund of a completed payment is a separate transaction for the full amount plus fee. Any agent
commission already credited is reversed through a separate adjustment entry. If the agent wallet
does not have enough funds, the unpaid reversal is tracked as an outstanding adjustment and
recovered from future commissions; the wallet must not become negative. This
commission-recovery rule is a team assumption requiring instructor confirmation.
Payment and integration behaviour
• ElectroCo uses REST/JSON and normally responds immediately.
• AquaCo uses XML/SOAP-style integration and may take approximately 2–4 seconds to respond.
Its biller-specific errors must be mapped to clear PayLink failure reasons.
• TopUpNet uses asynchronous processing. An Accepted response is not a final success; the
payment remains pending until a valid callback or later reconciliation result is received.
• A synchronous biller request that receives no response within 10 seconds becomes Unknown. The
10-second rule does not replace TopUpNet's asynchronous callback window.
• For TopUpNet, if no callback is received within 15 minutes after acceptance, the payment
becomes Unknown and follows the normal re-query/reconciliation process. This 15-minute
assumption remains pending instructor confirmation.
• An Unknown payment keeps its funds held. It must not be automatically refunded merely because
a timeout occurred.
• Unknown payments are re-queried after 1, 5 and 15 minutes from entering Unknown. If all checks
remain unanswered, the payment remains Unknown with funds held until reconciliation or a valid
later result resolves it.
• Repeated callbacks must not complete, fail or refund the same payment more than once.
Duplicate callbacks are ignored and logged; conflicting results are flagged for Support.
Security, velocity and audit
• A payment request must include a mandatory idempotency key. Repeating the same key with the
same request returns the original result; reusing the key with different request details is a conflict.
• The client generates the idempotency key. The proposed retention period is 24 hours and is
pending instructor confirmation.

## Source page 24

• A sixth new payment attempt in a rolling 60-second window triggers a 10-minute temporary block.
Replays using the same idempotency key are not new attempts.
• Manual account blocking prevents new payments, but payments already sent to a biller continue
through their normal lifecycle.
• Financial movements and administrative actions must be auditable with actor, timestamp and
reason.
• Notification failure does not reverse or change a completed payment. SMS and push are the
Phase 1 notification channels in the current team decision; email remains subject to instructor
confirmation.
Priority: Should

4.1 Consolidated Business Rules and Domain Constraints
The following rules are treated as the common business baseline across the requirements. They
should be implemented consistently by the relevant modules and covered by tests.
Wallet and money handling

5. Non-Functional Requirements

ID Quality Acceptance criteria Measurement
NFR-01 Correctness Zero double charges in
duplicate-payment tests. Zero
negative balances in
concurrent-payment tests.
Automated unit and integration tests
NFR-02 Performance Sustain at least 100
payments/second for 1 minute
against mock billers.
Load test results
NFR-03 Resilience Failure of one biller does not stop
payments to other billers.
Integration tests simulating outages
NFR-04 Modifiability Adding a biller changes only the
Biller Integration module and
configuration files.
Git diff of the adding commit shows no other modules
changed
NFR-05 Auditability 100% of money movements have an
audit record with who, when, why.
Test runs N money movements (payment, hold, release,
top-up, refund, commission, commission reversal) and
asserts audit records = number of ledger operations, each
with non-empty who/when/why
NFR-06 Testability At least 70% line coverage on
domain logic.
CI coverage report
NFR-07 Precision Exact decimal type for all money,
never float/double. Two decimal
places, half-up rounding.
Lint/static check fails the build on float/double for money.
Unit tests include a 33.33 EGP mobile top -up results in a
final 1.00 EGP fee after applying the minimum; a 100.37
EGP top-up results in a 1.51 EGP fee

6. Priorities

## Source page 25

Must Should Could
FR-1, 3, 4, 5, 6, 7, 8, 9, 10,
11, 12, 13, 14, 15, 16, 18,
20, 22, 25, 29, 30, 31, 34
FR-2, 17, 19, 21, 23, 24, 26, 32, 33, 35 FR-27, FR-28

Open Questions, Ambiguities, and Decisions
ID Topic Open Question Decision / Working
Assumption Status
Q1 Refunds for
Completed
Payments
Should a payment
that has reached
Completed be
refundable?
A Completed payment may be
refunded only through an
authorized Support action. The
refund must be recorded as a
separate financial transaction,
while the original payment and its
history remain unchanged. The
payment state model must
represent the refund flow.
Pending
Instructor
Confirmation
Q2 Agent
Commission
Reversal
What should
happen to an
agent’s
commission when
the related
customer payment
is refunded?
The commission must be
reversed through a separate
commission-adjustment ledger
entry. If the agent’s available
wallet balance is insufficient, the
unpaid adjustment must be
tracked and recovered from
future commissions. The agent
wallet must never become
negative.
Team
Assumption –
Pending
Instructor
Confirmation
Q3 Overlapping
Promotions
Can more than
one promotion be
active for the same
biller at the same
time?
The system will prevent
overlapping active promotions for
the same biller. An administrator
must resolve an existing
promotion before creating
another promotion with an
overlapping date range.
Team
Assumption
Q4 Daily
Transaction Limit
Which payment
statuses are
included when
calculating a
customer’s daily
payment limit?
FundsHeld, SentToBiller,
Unknown, and Completed
payments count toward the daily
limit. Failed, Rejected, and
Refunded payments are
excluded. Each payment is
counted only once, even if its
status changes during
processing.
Team
Assumption
Q5 Reconciliation
Mismatches
What should the
system do when
internal payment
records do not
match the biller’s
settlement report?
The system must flag the
mismatch for investigation and
record the difference. A
mismatch alone must not
automatically change the
payment status or trigger a
refund. An Unknown payment is
resolved using confirmed
settlement evidence: a confirmed
biller payment becomes
Completed; a confirmed absence
of payment becomes Failed and
the held funds are released.
Based on
Project Brief

## Source page 26

Q6 Business Day
and Time Zone
Which time zone
defines the
business day for
daily limits and
reports?
All business-day calculations and
daily reports will use the
Africa/Cairo time zone. A
business day runs from 00:00:00
to 23:59:59 local time.
Team
Assumption
Q7 Refund Amount
and Service Fee
Does a full refund
include the service
fee paid by the
customer?
A full refund returns the total
amount originally paid by the
customer, including the service
fee. The refund is recorded as a
separate financial transaction
and must preserve the original
payment and ledger history.
Pending
Instructor
Confirmation
Q8 Payment
Velocity and
Temporary
Blocking
How should the
system interpret
the rule that more
than five payments
within 60 seconds
causes a
temporary block?
The system counts new payment
attempts in a rolling 60-second
window, including rejected
attempts. An idempotent replay
of an existing request is not
considered a new attempt. The
sixth new attempt is rejected and
the initiating account is
temporarily blocked for 10
minutes.
Team
Assumption
Q9 Behaviour
During a
Temporary Block
Does a temporary
block stop
payments that
have already been
sent to a biller?
A temporarily blocked account
cannot initiate new payments.
Payments already sent to a biller
continue through their normal
lifecycle and must still be
resolved using callbacks, re-
queries, or reconciliation.
Team
Assumption
Q10 TopUpNet
Callback
Validation
How should the
system handle
duplicate, invalid,
or conflicting
TopUpNet
callbacks?
Only callbacks that represent
valid payment-state transitions
are accepted. Duplicate callbacks
are ignored and logged.
Conflicting callbacks are flagged
for Support review and must not
create duplicate financial
transactions. Callbacks
referencing unknown payments
are rejected and logged.
Team
Assumption
Q11 Notification Retry
Policy
What retry policy
applies when SMS
or Push
notification
delivery fails?
The same retry policy applies to
SMS and Push notifications. After
the initial failed delivery attempt,
the system performs up to three
additional retries. If delivery still
fails, the notification is marked
Undelivered. Notification failure
must not change the payment
status.
Team
Assumption
Q12 NetCo Batch
Payment
Processing
How should funds
be handled when a
NetCo payment is
submitted through
the optional batch
integration?
If NetCo batch processing is
included, the customer’s funds
remain held while the batch result
is pending. A successful
settlement result changes the
payment to Completed. A
confirmed failure releases the
held funds and changes the
payment to Failed.
Team
Assumption – If
NetCo Is
Supported
6.1 Additional Clarification
1. Refunds are separate financial transactions. The original payment and its ledger history must
never be deleted or overwritten.

## Source page 27

2. Agent commission reversal is separate from the customer refund. An agent wallet must not
become negative

3. Daily-limit validation and reservation of the payment amount must be atomic to prevent
concurrent requests from exceeding the limit

4. Payment-velocity rules apply to the account initiating the payment, whether the account
belongs to a Customer or an Agent.

5. Reconciliation mismatches must be investigated and must not be treated as automatic proof
that a payment succeeded or failed.

6. Notification delivery is independent of payment processing. A failed SMS or Push notification
must not reverse or otherwise alter a payment result.
