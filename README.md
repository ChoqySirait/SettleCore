# SettleCore

Automated Payment Reconciliation & Immutable Double-Entry Ledger Engine built with **.NET 10 (LTS)**, **Clean Architecture**, **PostgreSQL**, and a **React + TypeScript Ops Console**.

## Problem Statement

Multi-channel merchants and SMEs accepting QRIS, Virtual Accounts (VA), bank transfers, and cash face a recurring operational bottleneck: **manual payment reconciliation**. Finance teams export CSV/JSON settlement reports from multiple payment gateways and banks and match them against internal POS/order records by hand, resulting in silent cash discrepancies, timing mismatches on $T+1$ batch payouts, duplicate statement imports, and fragile audit trails.

## System Architecture

```mermaid
flowchart LR
    UI["Ops Console UI<br/>React + TypeScript + Vite<br/>localhost:5173"] -->|/api & /health| API["SettleCore.Api<br/>.NET 10 Minimal API + RFC 7807<br/>localhost:5093"]
    API --> ENG["Multi-Stage Reconciliation Engine<br/>Stages 0–5 + Dispute Workbench"]
    ENG --> LEDGER["Append-Only Double-Entry Ledger<br/>ImmutableJournalInterceptor + Trial Balance"]
    LEDGER --> DB[("PostgreSQL 16<br/>EF Core 10 + Unique Fingerprints")]
```

### Clean Architecture Layers

- `src/SettleCore.Domain`: Monetary value objects (`Money`, `StatementFingerprint`), immutable ledger (`Account`, `JournalEntry`, `JournalLine`), and reconciliation entities (`InternalInvoice`, `ExternalStatementLine`, `ReconciliationMatch`). **Zero external NuGet dependencies.**
- `src/SettleCore.Application`: Deterministic 5-stage `ReconciliationEngine`, `ReconciliationJournalFactory`, `DisputeResolutionService`, use-case orchestrators, DTOs, and port interfaces.
- `src/SettleCore.Infrastructure`: EF Core 10 + PostgreSQL (`Npgsql`), `ImmutableLedgerInterceptor`, repositories, `ChartOfAccountsSeeder`, RFC-4180 CSV & JSON parsers, and `SyntheticDatasetGenerator`.
- `src/SettleCore.Api`: Minimal API HTTP host (`/api/v1/...`), RFC 7807 `ProblemDetails` exception handling, CORS, and OpenAPI/Scalar documentation.
- `web/`: Austere "Ink & Paper Ledger" Ops Console with Overview KPIs, Ingestion & Data Explorer, Split-Pane Dispute Triage Workbench, and Real-Time Trial Balance & Journal Audit Log.

## 5 Real-World Edge Cases Solved

1. **MDR & Gateway Fee Deductions (QRIS 0.7%)**  
   A Rp100,000 QRIS sale settles net at Rp99,300. SettleCore decomposes the posting into a balanced 3-line journal: `DR Cash & Bank 99,300` + `DR MDR Expense 700` = `CR Accounts Receivable 100,000`.
2. **$T+1$ Batch Settlements (Many-to-One)**  
   Multiple Day-$T$ QRIS invoices (e.g., 4 invoices totaling Rp225,000 gross) settle as one Day-$T+1$ lump-sum bank payout of Rp223,425 net, matched deterministically into a single Many-to-One `ReconciliationMatch`.
3. **Duplicate & Overlapping Statement Uploads (Idempotency)**  
   Every statement line is hashed into a canonical 64-char SHA-256 `StatementFingerprint` (normalizing whitespace/casing) and enforced by both application deduplication and a unique database index.
4. **Unique Payment Codes & Partial Payments**  
   Bank transfers carrying unique trailing codes (e.g., `+Rp214` on Rp150,000) book `CR Payment Variance Income 214`, while reference-linked partial installments update `SettledAmount` without closing remaining balances.
5. **Forensic Auditability via Append-Only Reversals**  
   `ImmutableLedgerInterceptor` blocks `UPDATE` and `DELETE` on posted `JournalEntry` and `JournalLine` rows; corrections require posting a linked compensating reversal entry (`ReversesEntryId`).

## Full-Stack Local Quickstart

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (LTS)
- [Node.js 22+](https://nodejs.org/) & npm
- [Docker](https://www.docker.com/) & Docker Compose

### 1. Start PostgreSQL
```bash
cp .env.example .env
docker compose up -d
```

### 2. Start Backend API (`http://localhost:5093`)
```bash
dotnet restore
dotnet run --project src/SettleCore.Api
```
- Health check: `http://localhost:5093/health`
- Interactive OpenAPI (Scalar): `http://localhost:5093/scalar/v1`

### 3. Start Frontend Ops Console (`http://localhost:5173`)
```bash
cd web
npm install
npm run dev
```
Click **Seed Demo Data** and **Run Reconciliation** in the top bar to populate the 5-stage reconciliation dataset immediately.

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

## Verification & Test Coverage

- **Backend Unit Tests (`SettleCore.UnitTests`):** 48 tests covering Clean Architecture boundaries, `Money` ISO-4217/Banker's rounding precision, `StatementFingerprint` determinism, `JournalEntry` balance/reversal invariants, and all 5 `ReconciliationEngine` stages + ambiguity guards.
- **Backend Integration Tests (`SettleCore.IntegrationTests`):** 12 tests covering real SQLite relational persistence, `ImmutableLedgerInterceptor` enforcement, database unique fingerprint constraints, RFC-4180 CSV/JSON parser resilience, and end-to-end HTTP `WebApplicationFactory<Program>` workflows.
- **Frontend Unit Tests (`web/` Vitest):** 8 tests covering IDR currency/variance formatting, file upload validation, double-entry journal preview math, and RFC 7807 `ProblemDetails` parsing.

```bash
# Backend
dotnet build --configuration Release
dotnet test --configuration Release --no-build --verbosity normal

# Frontend
cd web && npm run typecheck && npm run test && npm run build
```
