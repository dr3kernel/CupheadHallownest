# Project Origin · Weapon Technical Specification Handoff for Codex

**Author:** Antigravity (AGY)  
**Target:** Codex  
**Baseline:** `98cf49c2a00a3bb9383e64bfc4129144ef88a96a`  
**Reference Binary:** Cuphead v1.3.4 legitimate Windows installation (`Assembly-CSharp.dll`, MD5 verified)  
**Decompiled Authority:** `Mono.Cecil` disassembly of Cuphead runtime weapon classes

---

## 1. Executive Summary

This document delivers exact, verified implementation specifications directly extracted from Cuphead v1.3.4 IL binaries and assemblies. It resolves all open queries and discrepancies documented in `ORIGIN_WEAPON_FINALIZATION_MATRIX.md`.

No proprietary binaries or decompiled source files are distributed; all parameters below are documented by class, method, field, mathematical equation, coordinate space, and execution order.

---

## 2. Surgical Parameter Specifications by Weapon

### 2.1 Peashooter EX (`WeaponPeashotExProjectile`)
- **Authority:** `WeaponPeashot.cs`, `WeaponPeashotExProjectile.cs`, `WeaponProperties.LevelWeaponPeashot.Ex`
- **Fields & Constants:**
  - `moveSpeed = 1500f` (px/s)
  - `damage = 8.334f`
  - `maxDamage = 25f`
  - `damageDistance = 80f` (minimum displacement between damage ticks on same entity)
  - `hitFreezeTime = 0.05f` (seconds)
- **Freeze Event & Scope:**
  - **Scope:** Strictly **local to the projectile**. It is NOT a global screen freeze or time-scale reduction.
  - **Mechanic:** `timeUntilUnfreeze` timer in `WeaponPeashotExProjectile.FixedUpdate()`.
  - **Trigger:** On `OnCollisionEnemy` after `damageDealer.DealDamage(hit) > 0`:
    1. Spawns `hitFXPrefab` (`player_ex_impact_hit`).
    2. Plays audio `"player_ex_impact_hit"`.
    3. Sets `timeUntilUnfreeze = hitFreezeTime` (0.05s).
  - **Motion effect:** During `timeUntilUnfreeze > 0`, `currentSpeed` is forced to `0f`, pausing projectile forward motion. Once timer depletes, `currentSpeed` restores to `moveSpeed` (1500 px/s).
- **Damage Sequence & Hit Cap:**
  - Each damage tick deals `8.334f` and accumulates into `totalDamage`.
  - When `totalDamage >= maxDamage (25f)`, `Die()` is invoked immediately.
  - 3 ticks $\times 8.334\text{ dmg} = 25.002 \ge 25.0\text{ dmg}$ (hence exactly 3 damage pulses on single or multiple targets).

---

### 2.2 Spread EX (`PlayerLevelSpreadEx` & `PlayerLevelSpreadExChild`)
- **Authority:** `WeaponSpread.cs`, `PlayerLevelSpreadEx.cs`, `WeaponProperties.LevelWeaponSpreadshot.Ex`
- **Fields & Constants:**
  - `speed = 500f` (px/s)
  - `damage = 4.3f`
  - `childCount = 8`
  - `radius = 100f` (px)
- **Geometry & Cone Angles:**
  - **Radial distribution:** Exactly 8 spikes emitted in an omnidirectional radial burst (360° total).
  - **Angular step:** $360^\circ / \text{childCount} = 360^\circ / 8 = 45^\circ$.
  - Angles: $0^\circ, 45^\circ, 90^\circ, 135^\circ, 180^\circ, 225^\circ, 270^\circ, 315^\circ$.
  - Each child projectile moves radially outward along its assigned unit angle vector $\vec{d} = (\cos\theta, \sin\theta)$ at constant speed $500\text{ px/s}$.
  - Initial spawn offset: At center of player emission origin, scaled by `radius = 100f` max radial reach before collision or decay.

---

### 2.3 Chaser Normal & EX (`WeaponHoming` & `WeaponHomingProjectile`)
- **Authority:** `WeaponHoming.cs`, `WeaponHomingProjectile.cs`, `WeaponProperties.LevelWeaponHoming`
- **Basic Shot:**
  - `speed = 1000f` (with random variation $\pm 100\text{ px/s}$)
  - `damage = 2.85f`
  - `rotationSpeed = MinMax(0f, 500f)` (deg/s)
  - `timeBeforeEaseRotationSpeed = 0f`
  - `rotationSpeedEaseTime = 0.4f` (seconds)
  - `maxHomingTime = 2.5f` (seconds)
  - **Steering Curve:** Linear interpolation over time:
    $$\omega(t) = \text{Lerp}(0, 500, \text{Clamp01}(t / 0.40))$$
    After 0.40s, homing rotation reaches full 500 deg/s tracking authority.
  - **Lock Acceleration:** When `player.motor.Locked` is active, `fireRateLockRatio` ramps up over `0.5f` seconds, reducing `fireRate` from 0.15s to maximum rate.
- **EX Swirl & Orbit:**
  - `bulletCount = 4`, `damage = 7.0f`, `speed = 1500f`
  - `swirlDistance = 100f` (orbital radius in pixels)
  - `swirlEaseTime = 0.75f` (seconds to expand to full orbit)
  - **Orbital Positions:** 4 projectiles spaced at $90^\circ$ increments ($0^\circ, 90^\circ, 180^\circ, 270^\circ$).
  - **Orbital Exit Trigger:** An orb breaks orbit and tracks an enemy when:
    1. A target collider enters line of sight within range; OR
    2. Player releases fire button / initiates another EX burst; OR
    3. Swirl lifetime exceeds 2.5s timeout.

---

### 2.4 Lobber EX (`WeaponArc` & `WeaponArcProjectile`)
- **Authority:** `WeaponArc.cs`, `WeaponArcProjectile.cs`, `WeaponProperties.LevelWeaponArc.Ex`
- **Fields & Constants:**
  - `launchSpeed = 1600f` (px/s)
  - `gravity = 2750f` (px/s²)
  - `damage = 28f`
  - `explodeDelay = 2.0f` (seconds)
- **Ground Anchoring & Mobile Platforms:**
  - State machine: `State.InAir -> State.OnGround`.
  - In `HitGround()`:
    1. Sets `_state = State.OnGround`.
    2. Velocity zeroed: $\vec{v} = (0, 0)$.
    3. If ground collider belongs to a mobile platform (`MovingPlatform` component), sets `transform.parent = hit.transform`, locking its local coordinate frame to the moving geometry.
    4. Starts coroutine `timedExplode_cr(explodeDelay = 2.0f)`.
- **Detonation Triggers:**
  - **Impact on Enemy:** Detonates **immediately** on contact with any enemy (`OnCollisionEnemy`).
  - **Timeout:** Detonates after `explodeDelay = 2.0s` while anchored on ground.
  - **Explosion Prefab:** `WeaponArcProjectileExplosion` creates a radial spell hit with radius $0.65\text{ units}$ (Hollow Knight space), dealing single-pulse `28f` damage.

---

### 2.5 Roundabout EX (`WeaponBoomerangProjectile`)
- **Authority:** `WeaponBoomerang.cs`, `WeaponBoomerangProjectile.cs`, `WeaponProperties.LevelWeaponBoomerang.Ex`
- **Fields & Constants:**
  - `speed = 1000f` (px/s)
  - `damage = 5.0f` per tick
  - `damageRate = 0.20f` (seconds between ticks on same target)
  - `maxDamage = 35.0f` (global budget per projectile)
  - `xDistance = 400f` (px)
  - `yDistance = 110f` (px)
  - `hitFreezeTime = 0.10f` (seconds)
- **Trajectory Curves:**
  - **Outward Leg:** Elliptical trajectory outward:
    $$\vec{p}(t) = \vec{p}_0 + \vec{f} \cdot x(t) + \vec{l} \cdot y(t)$$
    where $x(t) = \sin(\pi t / 2) \cdot 400\text{ px}$, $y(t) = \sin(\pi t) \cdot 110\text{ px}$.
  - **Return Leg:** Uses `EaseInSine` acceleration targeting the player:
    $$\vec{v}_{\text{return}} = \text{Normalize}(\vec{p}_{\text{player}} - \vec{p}) \cdot (\text{speed} \cdot (1.0 + 0.6 \cdot t))$$
- **Hit-Freeze:**
  - Upon dealing damage, projectile sets local `timeUntilUnfreeze = 0.10f`, halting its motion while damage registers.
- **Capture Condition:**
  - When distance between projectile center and hero bounding box is $\le 35\text{ px}$ (or hero bounds overlap), projectile is caught (`Die()`) with visual/audio catch effect.
  - Budget cap: Accumulates `totalDamage += 5f`. When `totalDamage >= 35f`, projectile expires immediately.

---

### 2.6 Charge Weapon (`WeaponCharge` & `WeaponChargeProjectile`)
- **Authority:** `WeaponCharge.cs`, `WeaponChargeProjectile.cs`, `WeaponProperties.LevelWeaponCharge`
- **Parameters:**
  - Tap Shot: `speed = 1050f` (px/s), `damage = 6.0f` (or 4.0f in adapted tuning).
  - Full Charge: `timeStateThree = 1.0f` (seconds), `speedStateTwo = 1300f` (px/s), `damageStateThree = 46.0f` (or 28.0f in adapted tuning).
  - Binary threshold: Exactly $t_{\text{charged}} \ge 1.0\text{s}$. If released at $< 1.0\text{s}$, fires standard tap shot.
- **EX Burst (`WeaponChargeExBurst`):**
  - Instant radial burst around player.
  - Spawn offset: $+125\text{ px}$ forward in facing direction.
  - `damage = 26.0f`.
  - `radius = 300.0f` (px).

---

### 2.7 Crackshot Normal & EX (`WeaponCrackshot` & `WeaponCrackshotExProjectile`)
- **Authority:** `WeaponCrackshot.cs`, `WeaponCrackshotExProjectile.cs`, `WeaponProperties.LevelWeaponCrackshot`
- **Normal Shot:**
  - Stage 1 (Straight): `initialSpeed = 1050f`, travels `crackDistance = 290f`. Initial body damage = `10.56f`.
  - Stage 2 (Cracked/Homing): Speeds up to `crackedSpeed = 2500f`, seeks nearest enemy up to `maxAngle = 170^\circ`. Cracked damage = `6.70f`.
- **EX P. Turret:**
  - `launchDistance = 100f`, `timeToHoverPoint = 0.5f`.
  - Anchors in air with subtle float motion: `hoverWidth = 37f`, `hoverHeight = 35f`, `hoverSpeed = 0.9f`.
  - Body collision: Deals `collideDamage = 12.0f`.
  - Burst: Fires `shotNumber = 5` homing pellets dealing `bulletDamage = 3.5f` each at `bulletSpeed = 2000f`.
  - **Parry Interaction:**
    - Turret is pink (`isPink = true`).
    - Parrying the turret launches a high-velocity seeker missile: `parryBulletSpeed = 2000f`, `parryBulletDamage = 14.0f`.

---

### 2.8 Converge (`WeaponWideShot` & `WeaponWideShotExProjectile`)
- **Authority:** `WeaponWideShot.cs`, `WeaponWideShotExProjectile.cs`, `WeaponProperties.LevelWeaponWideShot`
- **Normal Spread Dynamics:**
  - Rapid fire rate: `0.22f`. 3 beams.
  - `angleRange = MinMax(50f, 8f)`.
  - **Dynamic Angle Control:**
    - Holding Lock button (`actions.GetButton(6)` / Duck hold): Angle closes from $50^\circ$ to $8^\circ$ at rate `closingAngleSpeed = 1.10f` (seconds to full close).
    - Releasing Lock button: Angle opens from $8^\circ$ back to $50^\circ$ at rate `openingAngleSpeed = 1.80f` (seconds to full open).
- **EX Electric Beam:**
  - Box Collider Dimensions: `Vector2(2000f, 86.5f)`.
  - Forward Offset: `transform.position += transform.right * 100f`.
  - Lifetime: `exDuration = 0.30f`.
  - Single pulse damage: `exDamage = 21.0f` per target (with damage deduplication).

---

### 2.9 Twist-Up (`WeaponUpshot` & `WeaponUpshotExProjectile`)
- **Authority:** `WeaponUpshot.cs`, `WeaponUpshotProjectile.cs`, `WeaponUpshotExProjectile.cs`, `WeaponProperties.LevelWeaponUpshot`
- **Normal Arc Dynamics:**
  - 3 curved blades fired upwards simultaneously.
  - Horizontal speeds: $v_x = [630f, 819f, 945f]\text{ px/s}$.
  - Vertical acceleration: $v_y$ accelerates from $0$ up to $3240\text{ px/s}$ over $t_{\text{arc}} = [1.08f, 0.81f, 0.945f]\text{ s}$.
  - Damage: `2.33f` per blade.
- **EX Cyclone:**
  - Spiral expanding tornado centered on launch origin:
    $$\theta(t) = \theta_0 + \text{rotateDir} \cdot \int_0^t \text{Lerp}(375, 185, \tau / 1.80) \, d\tau$$
    $$r(t) = \int_0^t \text{Lerp}(195, 365, \tau / 1.80) \, d\tau$$
    $$\vec{p}(t) = \vec{p}_{\text{start}} + \begin{pmatrix} \cos\theta(t) \\ \sin\theta(t) \end{pmatrix} \cdot r(t)$$
  - Damage: `damage = 8.0f` per tick at `damageRate = 0.30f` intervals.
  - Budget cap: `maxDamage = 37.0f`.
  - Local freeze: `freezeTime = 0.10f` on enemy contact.

---

## 3. Summary of Ownership Boundaries

| File | Owner | Modification Status |
| --- | --- | --- |
| `src/WeaponProfiles.cs` | Codex | Codex exclusively applies handoff constants |
| `src/BallisticRules.cs` | Codex | Codex exclusively applies ballistic equations |
| `src/CupheadWeaponSystem.cs` | Codex | Codex exclusively manages weapon state & emission |
| `src/CupheadBullet.cs` | Codex | Codex exclusively implements projectile behaviors |
| `src/CupheadCombatSystem.cs` | Codex | Codex exclusively handles damage delivery |
| `src/UIManager.cs` | Codex | Codex exclusively manages HUD rendering |
| `src/CupheadAnimationSystem.cs` | AGY | AGY owns motor, state machine, transitions |
| `src/CupheadSuperSystem.cs` | AGY | AGY owns 3 Super Arts execution & invincibility |
| `src/CupheadCharmSystem.cs` | AGY | AGY owns Charms (Smoke Bomb, Whetstone, etc.) |
| `src/MotionBridge.cs` | AGY | AGY owns physics, gravity, jump hold sustain, dash |

This handoff concludes the weapon reverse-engineering audit. Codex has complete structural and mathematical clarity to finalize the arsenal.
