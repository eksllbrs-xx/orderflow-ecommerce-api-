# OrderFlow — E-Commerce Orders & Payments API

![CI](https://github.com/eksllbrs-xx/orderflow-ecommerce-api/actions/workflows/ci.yml/badge.svg)
![.NET](https://img.shields.io/badge/.NET-10%20LTS-512BD4?logo=dotnet&logoColor=white)
![MySQL](https://img.shields.io/badge/MySQL-8.4-4479A1?logo=mysql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-8-DC382D?logo=redis&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

A REST API for an online shop, built with **ASP.NET Core 10**, **MySQL** and **Redis**. It focuses on the parts of e-commerce that go wrong in production: **overselling stock, double-charging on retries, and duplicate or late payment webhooks.**

Payments go through **FakePay**, a payment-gateway simulator included in this repository. It has signed webhooks, retries, duplicate deliveries and refunds, so the whole system runs locally **with no third-party account or subscription**.

> **Project status: 🚧 in development (step 1 of 5).** The skeleton is done: API and FakePay services, MySQL and Redis health checks, Docker Compose and CI. Next: accounts and the product catalog with caching. See the [roadmap](#roadmap).

## What it will demonstrate

| Problem | Approach | Design note |
|---|---|---|
| Two buyers, one item left | Atomic conditional `UPDATE` reserves stock; zero rows updated → `409` | [ADR-002](docs/decisions.md#adr-002-reserve-stock-with-conditional-updates) |
| Client retries a checkout | `Idempotency-Key` header; the original response is replayed | [ADR-003](docs/decisions.md#adr-003-idempotency-keys-for-checkout) |
| Webhook delivered twice, forged, or late | HMAC signature + timestamp, event dedupe in the same transaction, refund if paid after expiry | [ADR-004](docs/decisions.md#adr-004-webhook-security-and-exactly-once-effects) |
| Customer never pays | Background worker expires the order and returns the stock | [requirements](docs/requirements.md) |
| Heavy product traffic | HybridCache (memory + Redis) with tag invalidation | [ADR-005](docs/decisions.md#adr-005-hybridcache-memory--redis-for-product-reads) |

More: [requirements](docs/requirements.md) · [architecture, ERD and payment flow](docs/architecture.md) · [design decisions](docs/decisions.md)

## Tech stack

| Layer | Technology |
|---|---|
| API | ASP.NET Core 10 minimal APIs, OpenAPI, Scalar docs UI |
| Data | EF Core 10, MySQL 8.4 (`MySql.EntityFrameworkCore`) |
| Cache | HybridCache with Redis |
| Payments | FakePay, an ASP.NET Core gateway simulator (this repo) |
| Logging & errors | Serilog, RFC 9457 ProblemDetails |
| Testing | xUnit v3, WebApplicationFactory, Testcontainers (real MySQL and Redis) |
| DevOps | Docker, Docker Compose, GitHub Actions |

Everything is free and open source.

## Project structure

```
src/
  OrderFlow.Domain/            # business rules: order state machine, stock, money
  OrderFlow.Api/               # the shop API
  OrderFlow.FakePay/           # payment gateway simulator
tests/
  OrderFlow.UnitTests/         # fast domain tests
  OrderFlow.IntegrationTests/  # API + FakePay in-process against real MySQL and Redis
docs/                          # requirements, architecture, decision records
```

## Getting started

### Option A — Docker Compose

Requires Docker.

```bash
git clone https://github.com/eksllbrs-xx/orderflow-ecommerce-api.git
cd orderflow-ecommerce-api
cp .env.example .env        # then change the passwords in .env
docker compose up --build
```

- API: http://localhost:8080 · interactive docs: http://localhost:8080/scalar
- Readiness (checks MySQL and Redis): http://localhost:8080/health/ready
- FakePay: http://localhost:8090/health

### Option B — run with the .NET SDK

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download), plus MySQL 8 and Redis (for example `docker compose up mysql redis`).

```bash
cd src/OrderFlow.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:OrderFlowDb" "Server=localhost;Port=3306;Database=orderflow;User=orderflow;Password=<your password>"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379"
dotnet run
```

### Configuration

| Setting | Environment variable | Description |
|---|---|---|
| `ConnectionStrings:OrderFlowDb` | `ConnectionStrings__OrderFlowDb` | MySQL connection string (required) |
| `ConnectionStrings:Redis` | `ConnectionStrings__Redis` | Redis connection string (required) |
| `Database:MigrateOnStartup` | `Database__MigrateOnStartup` | Apply EF migrations at startup (on in Development) |
| `Serilog:MinimumLevel:Default` | `Serilog__MinimumLevel__Default` | Log level (default `Information`) |

Secrets are never committed. Use `.env` (git-ignored) for Docker, and user-secrets or environment variables otherwise.

## Running the tests

```bash
dotnet test
```

The integration tests start disposable MySQL and Redis containers through Testcontainers, so **Docker must be running**. Current suite: **22 tests** (16 unit + 6 integration). They cover the order state machine and the health checks, including readiness failing when MySQL or Redis is down.

## Roadmap

- [x] Requirements, architecture and decision records
- [x] Skeleton: API + FakePay, health checks, Docker Compose, CI
- [ ] Accounts and product catalog with caching
- [ ] Cart, stock reservation and idempotent checkout
- [ ] Payments: FakePay sessions, signed webhooks, order expiry
- [ ] Fulfilment, refunds and order history

## License

[MIT](LICENSE) © 2026 Erika Llabres
