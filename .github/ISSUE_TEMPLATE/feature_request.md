---
name: Feature Request
about: Suggest a safe, verifiable improvement or hardware rule for TrueTick
title: "[Feature]: "
labels: enhancement
---

## Problem or Use Case
Describe the bottleneck, hardware scenario, or workflow improvement you want to address.

## Proposed Behavior
Explain how it should behave, including whether it should be read-only, `Recommended`, `Optional`, or `Maintenance`, and how it can be cleanly reverted.

## Safety & Reversibility Check
- [ ] Requires no background service, kernel driver, or third-party `Process.Kill`
- [ ] Does not touch anti-cheat, game `.ini`/`.cfg` files, or shader caches
- [ ] Has a deterministic, verifiable revert path

## Diagnostic Context (Optional)
If this relates to specific hardware detection, attach an anonymized TrueTick diagnostic report (`TT_YYMMDD_HHmm_LXXXX.md` / `DXXXX.md`).
