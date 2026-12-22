# SettleCore Sample Dataset

Generated deterministically from `SyntheticDatasetGenerator.GenerateRealisticMerchantDataset(seed: 42)` (`IDR` multi-channel SME merchant):

- **`invoices-sample.csv`**: 19 internal sales invoices across `BankTransfer`, `VirtualAccount`, `Cash`, and `Qris`.
- **`statements-sample.csv`**: 19 external bank/gateway statement lines exercising all core reconciliation scenarios:
  1. **Exact 1-to-1 (`INV-2026-001` .. `006`)**: `BankTransfer`, `VirtualAccount`, and `Cash` exact matches.
  2. **QRIS 0.7% MDR (`INV-2026-007` .. `010`)**: Net settlements with 3-line MDR expense journal postings.
  3. **Unique Payment Codes (`INV-2026-011` .. `014`)**: `BankTransfer` inflows with `+Rp101` to `+Rp899` variance income.
  4. **T+1 QRIS Batch Settlement (`INV-2026-015` .. `018`)**: 4 Day-T QRIS invoices settled as 1 net lump-sum payout on Day T+1.
  5. **Reference-Linked Partial Payment (`INV-2026-019`)**: Rp125,000 partial payment against a Rp300,000 invoice.
  6. **Duplicate & Edge Cases**: Messy whitespace/case duplicate of `INV-2026-001` (skipped idempotently), 1 `Outflow` bank admin fee (ignored), and 1 unknown inflow (flagged as `Disputed`).
