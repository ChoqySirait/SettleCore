# SettleCore Sample Dataset

Generated deterministically from `SyntheticDatasetGenerator.GenerateRealisticMerchantDataset(seed: 42)` (`IDR` multi-channel Indonesian SME merchant):

- **`invoices-sample.csv`**: 19 internal sales invoices (`INV/2026/12/0001` through `INV/2026/12/0019`) across `BankTransfer`, `VirtualAccount`, `Cash`, and `Qris` with SME customer/order descriptions.
- **`statements-sample.csv`**: 19 external bank/gateway statement lines exercising all core reconciliation scenarios:
  1. **Exact 1-to-1 (`INV/2026/12/0001` .. `0006`)**: `BIFAST/BCA/...`, `TRF/MANDIRI/...`, `VA/BCA/...`, `VA/BRI/...`, and `SETOR-TUNAI/KASIR-...` exact matches.
  2. **QRIS 0.7% MDR (`INV/2026/12/0007` .. `0010`)**: `QRIS/20261211/GOPAY-8841`, `OVO-3109`, `DANA-5520`, `SHOPEEPAY-7714` with 3-line MDR expense postings.
  3. **Unique Payment Codes (`INV/2026/12/0011` .. `0014`)**: `BankTransfer` inflows with `+Rp101` to `+Rp899` variance income.
  4. **T+1 QRIS Batch Settlement (`INV/2026/12/0015` .. `0018`)**: `SETTLE-BATCH/MIDTRANS/261214-01` settling 4 Day-T QRIS invoices as 1 net payout on Day T+1.
  5. **Reference-Linked Partial Payment (`INV/2026/12/0019`)**: `BIFAST/BNI/261215/7731 INV/2026/12/0019` paying Rp125,000 against a Rp300,000 invoice.
  6. **Duplicate & Edge Cases**: Messy whitespace/case duplicate of `BIFAST/BCA/261210/0192` (skipped idempotently), `OUTFLOW/SUPPLIER/261215-01` (ignored), and `TRF/BRI/261215/9914-UNREF` (flagged as `Disputed`).
