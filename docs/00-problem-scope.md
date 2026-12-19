# 00 - Problem Scope & MVP Boundaries

## Target Business Persona

**Multi-Channel SME Merchant** operating physical and/or online storefronts across fragmented payment rails:
- **QRIS** (e-wallets and mobile banking QR payments settled via aggregator/acquirer)
- **Bank Transfer / Virtual Account (VA)** (direct bank transfers and automated VA collections)
- **Cash** (POS-recorded physical tender deposited into bank accounts)

The merchant's finance/operations lead reconciles daily sales against gateway settlement reports and bank statements to confirm that every dollar/rupiah collected at checkout actually arrives in the settlement bank account, net of disclosed fees.

---

## Core Real-World Edge Cases

SettleCore v1 is explicitly designed to solve five high-frequency reconciliation failure modes:

1. **MDR & Gateway Fee Deductions**  
   Customers pay gross amount $G$, while the acquirer settles net amount $N = G - \text{MDR} - \text{Tax}$. Naive 1:1 amount matching fails; the engine must decompose gross, fee, and net into distinct ledger legs.
2. **T+1 / T+2 Batch Settlements (Many-to-One)**  
   Multiple individual POS/order transactions from Day $T$ are grouped into a single lump-sum payout on Day $T+1$ or $T+2$. The engine must support many-to-one batch matching against a single settlement credit.
3. **Duplicate & Overlapping Statement Uploads (Idempotency Hashing)**  
   Operators frequently re-upload the same CSV or export overlapping date windows (e.g., Jan 1–15 followed by Jan 10–20). Deterministic file and row-level SHA-256 fingerprints must reject or skip already-ingested lines without side effects.
4. **Unique Payment Codes & Partial Payments**  
   Bank transfers often include unique trailing digits (e.g., `100,047` instead of `100,000`) or arrive in multiple partial installments. The engine must track residual open balances and flag underpayments/overpayments deterministically.
5. **Auditability via Immutable Reversal Entries**  
   When an erroneous match, refund, or manual adjustment occurs, historical ledger rows must never be edited or deleted. Every correction must post a linked reversal journal entry preserving a complete forensic audit trail.

---

## MVP Scope (v1) vs Non-Goals

### In Scope (MVP v1)
- CSV/structured statement ingestion for internal sales, QRIS/gateway settlements, and bank statements with idempotent deduplication.
- Deterministic multi-stage matching engine (Exact Reference, Fee-Adjusted Net, Many-to-One Batch).
- Append-only double-entry ledger with balanced journal postings and reversal support.
- Exception queue for unmatched, partial, or fee-discrepancy items.
- RESTful API with OpenAPI specification and PostgreSQL persistence.

### Explicit Non-Goals (v1)
- Real-time direct bank scraping or undocumented private banking APIs.
- Automated outbound money movement / payout initiation.
- Multi-tenant SaaS billing, complex RBAC UI, or ERP/tax-filing integrations.
- ML/probabilistic fuzzy matching that cannot be deterministically explained to an auditor.
