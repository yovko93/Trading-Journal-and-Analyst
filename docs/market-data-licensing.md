# Market-data licensing and redistribution

TradingCoach code does not grant rights to receive, store, display, redistribute, or commercially use CME/Databento market data. Those rights depend on the exchange, provider, account classification, dataset, geography, display/non-display use, user count, retention, and deployment model.

Before enabling production ingestion, the operator must verify the current agreements and fees with the provider/exchange, including:

- whether the organization and each user are professional or non-professional
- display versus non-display/application use
- historical versus real-time/live entitlements
- internal use, derived data, redistribution, screenshots/exports, and public display
- storage duration, backup, disaster recovery, audit, and deletion requirements
- whether an API key may be shared by a service and how access must be controlled
- obligations when a user/account is disabled or an entitlement ends

The application therefore ships with Databento disabled, no credential, no live subscription, no public sharing endpoint, and no automatic retention deletion. `OneMinuteRetentionDays` is a configuration placeholder only; operators must implement and validate a retention/deletion policy appropriate to their agreements before relying on it.

The synthetic fixture is generated test data and is always labeled `SYNTHETIC-NOT-MARKET-TRUTH`. It is suitable for local functional testing but must not be represented as exchange data, used for market conclusions, or confused with licensed history.

External ICT AI interpretation is separately disabled by default. Exact local preview is permitted, but provider queueing and Worker dispatch require both `MarketAnalysis:Ai:Enabled=true` and `MarketAnalysis:Ai:MarketDataAiUseApproved=true`. The approval switch is a deployment-owner attestation, not an entitlement decision by the software. Version 1 sends bounded derived feature/scenario context and no raw candle history, DBN, provider payload, or order-book data. Derived/non-display processing can still be licensed activity, so minimization does not replace agreement review.

This document is operational guidance, not legal advice. Consult the current [Databento documentation](https://databento.com/docs) and applicable CME/provider agreements for authoritative terms.
