# ADR 001: Clean Architecture, Monetary Precision & Append-Only Ledger

- **Status:** Accepted
- **Date:** 2026-12-19
- **Decision Makers:** SettleCore Architecture

## Context

SettleCore is a financial reconciliation and double-entry accounting system. Financial systems are uniquely sensitive to three failure modes:
1. Tight coupling between business invariants and persistence/framework code, making correctness difficult to prove and test.
2. Binary floating-point rounding errors in monetary calculations.
3. Silent mutation or deletion of historical accounting records, breaking auditability and regulatory trust.

## Decisions

### 1. .NET 10 (LTS) with Strict Clean Architecture Boundaries
We adopt **.NET 10 (LTS)** and enforce a strict inward-pointing dependency graph:
- `SettleCore.Domain` has **zero external NuGet dependencies**. It contains only pure domain types, value objects, ledger invariants, and domain events/exceptions.
- `SettleCore.Application` depends solely on `SettleCore.Domain` and defines repository/gateway ports.
- `SettleCore.Infrastructure` implements Application ports (EF Core, PostgreSQL, CSV parsers).
- `SettleCore.Api` acts purely as the HTTP transport and DI composition root.

Automated architecture tests in `SettleCore.UnitTests` continuously verify that `Domain` never references `Application`, `Infrastructure`, or `Api`.

### 2. Monetary Representation (`decimal` + ISO-4217 Currency)
All monetary quantities **MUST** use C# `decimal` (base-10 128-bit floating point) paired explicitly with an **ISO-4217** 3-letter currency code (e.g., `IDR`, `USD`, `SGD`).
- `float` and `double` are strictly prohibited for monetary amounts, fees, rates, or balances because base-2 IEEE-754 representation cannot accurately represent base-10 fractions (e.g., `0.1 + 0.2 != 0.3`).
- Cross-currency arithmetic without explicit FX conversion must be rejected at the domain boundary.

### 3. Strictly Append-Only Double-Entry Ledger
The ledger is **immutable and append-only**:
- Every financial posting is a `JournalEntry` composed of two or more `LedgerLine`s where `SUM(Debits) == SUM(Credits)` per currency.
- `UPDATE` and `DELETE` operations on posted journal entries or ledger lines are forbidden at both the application and database design levels.
- Any correction, void, or chargeback adjustment **MUST** be recorded as a new compensating **Reversal Entry** referencing the original `JournalEntryId`.

## Consequences

- **Positive:** Domain logic can be exhaustively unit-tested in milliseconds without a database; monetary arithmetic is exact; every cent/rupiah is forensically traceable.
- **Negative:** Requires explicit mapping between domain entities and persistence models, and additional discipline to model corrections as reversals rather than in-place updates.
