Interpret the same AsOfUtc context for NQ, ES, and YM. Preserve the exact schemaVersion and AsOfUtc.

For each instrument, summarize conflicts between deterministic timeframes without overwriting them. Select a draw on liquidity only from an active supplied liquidity feature. Select primary or alternative scenarios only from supplied deterministic scenarios and copy every model, direction, state, score, entry, invalidation, objective price, and objective feature ID exactly.

candidate_long and candidate_short require an Eligible or Triggered primary scenario of matching direction and complete data. Watching scenarios may only support wait_for_confirmation or no_trade. Critical gap, roll, or incomplete-session flags prohibit candidate decisions. Use NO TRADE as a successful result when evidence does not justify a candidate.

Use scenario factor rule codes verbatim in satisfied and missing confirmation arrays. Evidence IDs must belong to the same instrument or to supplied cross-market SMT evidence. SMT details must copy a supplied SMT record. Keep prose compact, evidence-grounded, and free of invented ICT facts.
