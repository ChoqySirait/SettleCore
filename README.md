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
   A predictable 5-stage matching pipeline (Exact, MDR Tolerance, Unique Payment Code, $T+1$ Many-to-One Batch Settlement, and Reference-Linked Partial Settlement) with ambiguity collision guards and discrepancy classification.
2. **Idempotent Ingestion**  
   Every statement line is fingerprinted using a canonical SHA-256 hash (`StatementFingerprint`) and guarded by both application deduplication and a PostgreSQL unique index.
3. **Immutable Double-Entry Ledger**  
   All postings are balanced debit/credit journal entries (`SUM(Debits) == SUM(Credits)`). Posted `JournalEntry` and `JournalLine` rows are strictly append-only (enforced by domain invariants and `ImmutableLedgerInterceptor`); corrections use compensating reversal entries.

## Solution Structure & Dependency Rule

SettleCore enforces strict **Clean Architecture** boundaries—dependencies point strictly inward toward `Domain`:

```text
SettleCore.Api ──▶ SettleCore.Application ──▶ SettleCore.Domain
       │                                              ▲
       └──────────▶ SettleCore.Infrastructure ────────┘ (via Application)
```

- `src/SettleCore.Domain`: Monetary value objects (`Money`, `StatementFingerprint`), immutable ledger (`Account`, `JournalEntry`, `JournalLine`), and reconciliation entities (`InternalInvoice`, `ExternalStatementLine`, `ReconciliationMatch`). **Zero external NuGet dependencies.**
- `src/SettleCore.Application`: Multi-stage `ReconciliationEngine`, `ReconciliationJournalFactory`, `DisputeResolutionService`, use-case orchestrators, DTOs, and port interfaces.
- `src/SettleCore.Infrastructure`: EF Core 10 + PostgreSQL (`Npgsql`), `ImmutableLedgerInterceptor`, repositories, `ChartOfAccountsSeeder`, RFC-4180 CSV & JSON parsers, and `SyntheticDatasetGenerator`.
- `src/SettleCore.Api`: Minimal API HTTP host (`/api/v1/...`), RFC 7807 `ProblemDetails` exception handling, CORS, and OpenAPI/Scalar docs.
- `tests/SettleCore.UnitTests`: Domain invariant, architecture boundary, and reconciliation engine tests.
- `tests/SettleCore.IntegrationTests`: Real SQLite relational persistence, idempotency, immutability, parser resilience, and end-to-end HTTP `WebApplicationFactory<Program>` tests.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (LTS)
- [Docker](https://www.docker.com/) & Docker Compose (for local PostgreSQL)

## Local Quickstart

### 1. Start Local Database
```bash
cp .env.example .env
docker compose up -d
```

### 2. Build & Test
```bash
dotnet restore
dotnet build --configuration Release --no-restore
dotnet test --configuration Release --no-build --verbosity normal
```

### 3. Run API & Explore OpenAPI Docs
```bash
dotnet run --project src/SettleCore.Api
```

- Health check: `GET /health`
- Interactive API docs (Scalar, Development): `http://localhost:5093/scalar/v1`
- OpenAPI spec: `http://localhost:5093/openapi/v1.json`

## REST API Endpoints (`/api/v1`)

| Method | Route | Description |
| --- | --- | --- |
| `GET` | `/health` | Service health probe |
| `POST` | `/api/v1/demo/seed` | Idempotently seed deterministic synthetic merchant dataset (`?seed=42`) |
| `POST` | `/api/v1/ingestion/invoices` | Upload internal invoices (`.csv` / `.json`, max 10 MB) |
| `POST` | `/api/v1/ingestion/statements` | Upload external bank/gateway statements (`.csv` / `.json`, max 10 MB) |
| `POST` | `/api/v1/reconciliation/run` | Run deterministic 5-stage reconciliation and post ledger journals |
| `GET` | `/api/v1/reconciliation/summary` | Operational reconciliation KPIs and ledger balance check |
| `GET` | `/api/v1/reconciliation/matches` | Paginated reconciliation matches (`strategy`, `channel`) |
| `GET` | `/api/v1/invoices` | Paginated internal invoices (`status`, `channel`, `search`) |
| `GET` | `/api/v1/statements` | Paginated statement lines (`matchStatus`, `channel`, `direction`) |
| `GET` | `/api/v1/disputes` | Disputed statements enriched with candidate open invoices |
| `POST` | `/api/v1/disputes/{statementLineId}/resolve` | Manually resolve dispute with variance & post balanced journal |
| `POST` | `/api/v1/invoices/{invoiceId}/write-off` | Write off remaining invoice balance & post write-off journal |
| `GET` | `/api/v1/ledger/accounts` | Chart of accounts with computed debit/credit totals & net balances |
| `GET` | `/api/v1/ledger/entries` | Paginated immutable journal audit log (`search`, `onlyReversals`) |
| `POST` | `/api/v1/ledger/entries/{entryId}/reverse` | Post compensating reversal entry for a posted journal |
| `GET` | `/api/v1/ledger/trial-balance` | Full double-entry Trial Balance (`isBalanced` verification) |
