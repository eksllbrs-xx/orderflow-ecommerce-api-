# Architecture Decision Records

## ADR-001: A payment-gateway simulator instead of a real provider

**Context.** Real payment providers need an account, and some need a business registration or charge fees. The project must be free to build and run for anyone who clones it. The engineering that matters is the same with any provider: create a payment session, receive signed and possibly duplicated webhooks, handle refunds.

**Decision.** `OrderFlow.FakePay` is a small ASP.NET Core service in this repository that behaves like a hosted-checkout provider:
- `POST /v1/payments` creates a payment and returns a checkout URL
- `POST /v1/payments/{id}/simulate` stands in for the customer paying (or failing to pay) on the hosted page
- it sends webhooks signed with HMAC-SHA256 (`t=<unix time>,v1=<hex signature>` over `"<t>.<body>"`), the same scheme Stripe uses, and retries them until it gets a 2xx
- it can be configured to deliver every webhook twice, to prove that the shop handles duplicates
- `POST /v1/payments/{id}/refund` refunds a payment

The API talks to it through an `IPaymentGateway` interface, so a real provider would be one new class.

**Consequences.** No money moves and no third-party account is needed. FakePay does not reproduce provider-specific details such as 3-D Secure or disputes.

## ADR-002: Reserve stock with conditional UPDATEs

**Context.** "Read stock, check it, write stock − n" is a race condition: two buyers can both read 1 and both buy.

**Options.** (1) Optimistic concurrency on the product row with retries. (2) `SELECT … FOR UPDATE` then update. (3) A single conditional `UPDATE … SET StockOnHand = StockOnHand - @q WHERE Id = @id AND StockOnHand >= @q`.

**Decision.** Option 3, one statement per order line inside one transaction, lines processed in a fixed order (by product id) so two orders can't deadlock by locking the same rows in opposite order. If any statement updates zero rows, the transaction rolls back and the API returns `409` with the SKUs that are short.

**Consequences.** The database does the check and the write as one atomic step: no retries, no long-held locks. Stock is reserved at checkout, not at "add to cart". An unpaid order holds its stock until it is paid, cancelled or expires.

## ADR-003: Idempotency keys for checkout

**Context.** Clients retry when a response is lost. Without protection, a retried checkout creates a second order and reserves stock twice.

**Decision.** `POST /api/checkout` requires an `Idempotency-Key` header (1–100 characters, chosen by the client, typically a UUID). Keys are stored per user with a SHA-256 hash of the request body.
- The key row is inserted **before** the work is done, with no response yet. The primary key `(UserId, Key)` makes concurrent duplicates fail fast with `409 Request in progress`.
- When the work finishes, the response (status + body) is saved on the key row, and repeats get exactly that response.
- Same key with a different body returns `422`. Keys expire after 24 hours.
- If the work fails with an error, the key row is deleted, so the client can retry with the same key.

**Consequences.** Retries are safe for clients that follow the standard pattern (the IETF `Idempotency-Key` HTTP header draft). The stored responses use some extra storage, cleaned up by age.

## ADR-004: Webhook security and exactly-once effects

**Decision.**
- **Authenticity:** HMAC-SHA256 over `"<timestamp>.<raw body>"` with a shared secret, compared in constant time (`CryptographicOperations.FixedTimeEquals`). Timestamps older than 5 minutes are rejected to limit replay.
- **At-most-once effects:** the event id is inserted into `processed_webhooks` in the **same transaction** as the order change. A duplicate delivery hits the primary key, changes nothing and still returns `200`, so the gateway stops retrying.
- **Races with expiry:** orders carry a `Version` concurrency token. If the expiry worker and a "payment succeeded" webhook race, one loses and retries against the fresh state. A payment that arrives after expiry triggers an automatic refund (FR-12).

## ADR-005: HybridCache (memory + Redis) for product reads

**Context.** Product pages are read far more often than they change.

**Decision.** .NET's `HybridCache` with Redis as the shared second level. Product detail and list pages are cached for 60 seconds and tagged `products`. Every product write removes that tag. HybridCache also prevents a "stampede": many simultaneous misses for the same key cause one database query, not many.

**Consequences.** Stock numbers on product pages can be up to 60 seconds old. That's acceptable because checkout always checks stock in the database (ADR-002).

## ADR-006: Simple JWT auth

**Context.** The author's ClinicBook project already shows a full token design (rotating refresh tokens, reuse detection, lockout). Repeating it here would add code without adding new evidence.

**Decision.** Register / login with hashed passwords and a 60-minute JWT access token. Roles: `Customer`, `Admin`, with the first admin seeded from configuration.

**Consequences.** Smaller auth surface. Refresh tokens are listed as a known gap rather than half-implemented.

## ADR-007: Same base stack as ClinicBook

.NET 10 LTS, EF Core 10 with Oracle's `MySql.EntityFrameworkCore` provider, MySQL 8.4, xUnit v3 with Testcontainers, Serilog, RFC 9457 ProblemDetails, OpenAPI with Scalar. All are free and open source. Integration tests run the API and FakePay in-process with `WebApplicationFactory`, wired to each other through in-memory HTTP handlers, so tests need no network ports.
