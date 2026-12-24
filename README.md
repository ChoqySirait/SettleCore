# SettleCore

[![SettleCore CI](https://github.com/ChoqySirait/SettleCore/actions/workflows/ci.yml/badge.svg)](https://github.com/ChoqySirait/SettleCore/actions/workflows/ci.yml)

Deterministic payment reconciliation engine and append-only double-entry ledger for multi-channel SME operations, built with .NET 10, PostgreSQL, and React.

## Interface Preview

<!--
Add screenshots under docs/screenshots/ and uncomment below:
![Operations Overview](docs/screenshots/overview.png)
![Dispute Triage Workbench](docs/screenshots/dispute-queue.png)
![Double-Entry Ledger & Trial Balance](docs/screenshots/ledger.png)
-->

## Architecture & Reconciliation Pipeline

```mermaid
flowchart LR
    ING["Statement & Invoice Ingestion<br/>(CSV / JSON + SHA-256 Fingerprint)"] --> MATCH["5-Stage Deterministic Matching<br/>Exact · MDR Tolerance · Unique Code · Batch · Partial"]
    MATCH -->|Matched| LEDGER["Append-Only Double-Entry Ledger<br/>(ImmutableJournalInterceptor)"]
    MATCH -->|Unmatched / Ambiguous| DISPUTE["Dispute Triage Workbench<br/>(5200 Write-Off / 5100 MDR)"]
    DISPUTE -->|Manual Resolution| LEDGER
    LEDGER --> TB["Real-Time Trial Balance<br/>(SUM Debits == SUM Credits)"]
```

## Key Engineering Decisions

- **Append-Only Ledger & Compensating Reversals:** `JournalEntry` and `JournalLine` rows are strictly immutable. Domain invariants and `ImmutableLedgerInterceptor` reject `Modified` and `Deleted` EF Core states on posted entries; adjustments require posting a linked compensating reversal (`ReversesEntryId`) that swaps debits and credits.
- **Financial Precision:** Monetary values use C# `decimal` paired with ISO-4217 currency codes inside the `Money` value object, persisted as `numeric(18,4)` (`HasPrecision(18, 4)`) in PostgreSQL, and rounded using `MidpointRounding.ToEven` to prevent binary floating-point drift.
- **Deterministic & Idempotent Processing:** Incoming statement lines are canonicalized into a 64-character SHA-256 `StatementFingerprint` (normalizing channel, whitespace/casing in reference, value date, currency, amount, and direction) enforced by both Stage 0 application deduplication and a unique database index.
- **Domain-Accurate Shortfall Mapping:** Manual dispute resolutions with a negative variance (shortfall) default to `5200 · Uncollectible Write-Off Expense` while allowing explicit operator allocation to `5100 · Payment Gateway MDR Expense`. Invalid account codes are rejected with HTTP 400.
- **RFC 7807 Error Contract:** `GlobalExceptionHandler` translates domain violations (`422` with `errorCode`), invalid inputs (`400`), missing entities (`404`), and uniqueness conflicts (`409`) into structured `ProblemDetails` payloads.

## Solution Structure & Tech Stack

```text
SettleCore/
├── src/
│   ├── SettleCore.Domain/          # Value objects, double-entry ledger, reconciliation entities (zero dependencies)
│   ├── SettleCore.Application/     # 5-stage engine, journal factory, orchestrators, DTOs, port contracts
│   ├── SettleCore.Infrastructure/  # EF Core 10, Npgsql, ImmutableLedgerInterceptor, CSV/JSON parsers, seeder
│   └── SettleCore.Api/             # Minimal API host (/api/v1), ProblemDetails, CORS, OpenAPI/Scalar
├── tests/
│   ├── SettleCore.UnitTests/       # Domain, architecture boundary, and engine unit tests
│   └── SettleCore.IntegrationTests/# Relational persistence, idempotency, immutability, and HTTP API tests
├── web/                            # React 19 + TypeScript + Vite + Tailwind Ops Console
├── samples/                        # Sample Indonesian SME invoices and bank/QRIS statements CSVs
└── docs/                           # Problem scope and ADRs
```

- **Backend:** .NET 10 (LTS), ASP.NET Core Minimal APIs, Entity Framework Core 10, PostgreSQL 16 (`Npgsql`), Scalar OpenAPI
- **Frontend:** React 19, TypeScript (strict), Vite 6, Tailwind CSS, `lucide-react`, Vitest
- **Testing:** xUnit, `Microsoft.AspNetCore.Mvc.Testing`, SQLite in-memory relational harness, Vitest

## Local Quickstart

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 22+](https://nodejs.org/) & npm
- [Docker](https://www.docker.com/) & Docker Compose

### Run the Stack

1. **Configure environment and start PostgreSQL 16:**
   ```bash
   cp .env.example .env
   docker compose up -d
   ```

2. **Start the .NET 10 API (`http://localhost:5093`):**
   ```bash
   dotnet restore
   dotnet run --project src/SettleCore.Api
   ```

3. **Start the React Ops Console (`http://localhost:5173`):**
   ```bash
   cd web
   npm install
   npm run dev
   ```

### Local URLs & Sample Data

- **Ops Console UI:** `http://localhost:5173`
- **API Health Check:** `http://localhost:5093/health`
- **Scalar OpenAPI Reference:** `http://localhost:5093/scalar/v1`
- **Sample Data:** Use the **Sandbox** menu in the bottom-left sidebar (`Load Sample Data` / `Reset Workspace`) to load or reset the deterministic Indonesian SME dataset (`INV/2026/12/0001`–`0019` across QRIS, BI-FAST/Mandiri/BNI/BRI transfers, Virtual Accounts, Cash, T+1 Batch Settlement, and an unmatched dispute).

## Testing

```bash
# Backend build and unit + integration suites
dotnet test --configuration Release

# Frontend typecheck, unit tests, and production bundle
cd web
npm run typecheck
npm run test
npm run build
```
