# SettleCore

Automated Payment Reconciliation & Immutable Double-Entry Ledger Engine built with **.NET 10 (LTS)** and **Clean Architecture**.

## Problem Statement

Multi-channel merchants and SMEs accepting QRIS, Virtual Accounts (VA), bank transfers, and cash face a recurring operational bottleneck: **manual payment reconciliation**. Finance teams export CSV/Excel settlement reports from multiple payment gateways and banks and match them against internal POS/order records by hand.

This manual workflow leads to:
- **Silent cash discrepancies** from unrecorded Merchant Discount Rate (MDR) fees, chargebacks, or partial payments.
- **Timing mismatches** caused by $T+1$ / $T+2$ batch settlements where dozens of individual customer transactions settle as a single net bank payout.
- **Duplicate or overlapping statement imports** that inflate balances when no idempotency guard exists.
- **Fragile audit trails** when adjustments are made by mutating historical rows instead of recording compensating entries.

## Core Architectural Pillars

1. **Deterministic Multi-Stage Reconciliation**  
   A predictable, rule-driven matching pipeline (exact reference, net-after-fee tolerance, and many-to-one batch aggregation) with explicit match confidence and discrepancy classification.
2. **Idempotent Ingestion**  
   Every uploaded statement file and parsed transaction line is fingerprinted using deterministic cryptographic hashes so re-uploads or overlapping date ranges never create duplicate ledger postings.
3. **Immutable Double-Entry Ledger**  
   All financial state changes are recorded as balanced debit/credit journal entries (`SUM(Debits) == SUM(Credits)`). Posted entries are strictly append-only; corrections are performed exclusively via compensating reversal entries.

## Solution Structure & Dependency Rule

SettleCore enforces strict **Clean Architecture** boundaries—dependencies point strictly inward toward `Domain`:

```text
SettleCore.Api ──▶ SettleCore.Application ──▶ SettleCore.Domain
       │                                              ▲
       └──────────▶ SettleCore.Infrastructure ────────┘ (via Application)
```

- `src/SettleCore.Domain`: Core domain model, monetary value objects, ledger invariants, and domain exceptions. **Zero external NuGet dependencies.**
- `src/SettleCore.Application`: Use cases, reconciliation orchestration, port interfaces, and validation. References `Domain` only.
- `src/SettleCore.Infrastructure`: Persistence, statement parsers, external gateway adapters, and system clock/idempotency implementations. References `Application`.
- `src/SettleCore.Api`: Minimal API HTTP host, OpenAPI/Scalar documentation, health checks, and composition root.
- `tests/SettleCore.UnitTests`: Fast unit tests and architecture boundary assertions.
- `tests/SettleCore.IntegrationTests`: End-to-end API tests powered by `WebApplicationFactory<Program>`.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (LTS)
- [Docker](https://www.docker.com/) & Docker Compose (for local PostgreSQL)

## Local Development Commands

### Start Local Database
```bash
cp .env.example .env
docker compose up -d
```

### Build & Test
```bash
dotnet restore
dotnet build --configuration Release --no-restore
dotnet test --configuration Release --no-build --verbosity normal
```

### Run API
```bash
dotnet run --project src/SettleCore.Api
```

In `Development`, interactive OpenAPI documentation is available via Scalar at `/scalar/v1` and health status at `GET /health`.
