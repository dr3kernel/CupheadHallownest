# Project Origin — Absolute Fidelity Evidence & Telemetry

This directory contains verified telemetry, differential matrices, and regression proofs for the Project Origin character fidelity reconstruction inside Hollow Knight.

## Highlights of this Delivery:
1. **Critical Landing Fix:**
   - Decoupled physical ground detection from Hollow Knight's `cState.onGround` during hard landing.
   - Eliminates residual somersault sphere spinning upon landing from high falls.
   - Restores immediate execution of the authentic `cuphead_intro_a` pants adjustment animation sequence upon ground contact.
   - Verified across short, medium, long, and cinematic falls.
2. **Peashooter Scale Restoration:**
   - Corrected bullet sprite scaling to authentic 1:1 pixel scale (`PixelScale = 0.01168014f`).
   - Eliminates the ~26% shrinkage caused by `ScaleSequenceWidth`.
3. **87 Passing Tests:**
   - 82 baseline tests + 5 proven regression tests in `OriginWeaponFidelity`.
   - Zero failures across all suites (`OriginWeaponFidelity`, `AthenaRules`, `OriginPresentation`, Python verification & isolation).
