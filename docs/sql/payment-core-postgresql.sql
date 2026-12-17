-- Part A owned tables. Applied idempotently at API startup after Part B EF migrations.
CREATE TABLE IF NOT EXISTS payment_core_payment (
    payment_id uuid PRIMARY KEY,
    amount numeric(18,2) NOT NULL CHECK (amount > 0),
    currency varchar(3) NOT NULL,
    created_at timestamptz NOT NULL,
    status varchar(20) NOT NULL,
    customer_id uuid NOT NULL,
    fee_amount numeric(18,2) NOT NULL CHECK (fee_amount >= 0),
    customer_contact text NOT NULL DEFAULT '',
    biller_code varchar(30) NOT NULL,
    idempotency_key varchar(128) NOT NULL UNIQUE,
    biller_submitted boolean NOT NULL DEFAULT FALSE
);
ALTER TABLE payment_core_payment ADD COLUMN IF NOT EXISTS biller_submitted boolean NOT NULL DEFAULT FALSE;
CREATE TABLE IF NOT EXISTS payment_core_idempotency (
    idempotency_key varchar(128) PRIMARY KEY,
    request_hash varchar(64) NOT NULL,
    payment_id uuid NULL REFERENCES payment_core_payment(payment_id),
    response_status_code integer NOT NULL DEFAULT 0,
    response_body jsonb NOT NULL DEFAULT '{}'::jsonb,
    is_completed boolean NOT NULL DEFAULT FALSE,
    created_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_payment_core_payment_status_created ON payment_core_payment(status, created_at);
