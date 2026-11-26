using System;
using UnityEngine;
using Weapon = CupheadHallownest.ModEntry.Weapon;

namespace CupheadHallownest
{
    internal sealed class CupheadWeaponSystem
    {
        private readonly ModEntry mod;
        private float nextShot;
        private int shots;

        internal CupheadWeaponSystem(ModEntry mod) { this.mod = mod; }

        private float lastShot = -100f;
        private float lastHeld = -100f;

        internal float CurrentCadence
        {
            get
            {
                switch (weapon)
                {
                    case Weapon.Peashooter: return BallisticRules.PeashooterCadence;
                    case Weapon.Spread: return BallisticRules.SpreadCadence;
                    case Weapon.Chaser: return 0.15f;
                    case Weapon.Lobber: return 0.33f;
                    case Weapon.Roundabout: return 0.25f;
                    case Weapon.Charge: return 0.25f;
                    case Weapon.Converge: return 0.22f;
                    case Weapon.TwistUp: return 0.20f;
                    case Weapon.Crackshot: return BallisticRules.CrackshotCadence;
                    default: return BallisticRules.PeashooterCadence;
                }
            }
        }

        internal bool Shooting => Time.time - lastHeld < 0.18f || Time.time - lastShot < (CurrentCadence + 0.05f);

        private Weapon weapon = Weapon.Peashooter;
        private static readonly string[] WeaponNames = Enum.GetNames(typeof(Weapon));
        internal Weapon CurrentWeapon => weapon;

        private bool charging, chargeRelease;
        private float chargeStarted, chargeDuration;
        private int roundaboutIndex;
        private static readonly float[] RoundaboutTurn = { 550f, 450f, 520f, 480f };
        private static readonly float[] RoundaboutLateral = { 100f, 50f, 80f, 70f };
        private static readonly float[] TwistUpHorizontal = { 630f, 819f, 945f };
        private static readonly float[] TwistUpRamp = { 1.08f, 0.81f, 0.945f };


        internal void Suspend()
        {
            charging = false;
            mod.Visual?.ResetEmission();
            CupheadAudioSystem.StopFiringLoop();
        }

        internal void Reset()
        {
            Suspend();
            lastShot = lastHeld = -100f;
            nextShot = 0f;
            chargeRelease = false;
        }

        internal void CycleWeapon(bool forward = true)
        {
            Suspend();
            for (int i = 0; i < 9; i++)
            {
                int delta = forward ? 1 : -1;
                int next = (int)weapon + delta;
                if (next < 0) next = 8;
                else if (next > 8) next = 0;
                weapon = (Weapon)next;

                if (mod.Atlas.HasWeapon(weapon.ToString())) break;
            }
            nextShot = 0;
            CupheadAudioSystem.Play("sfx_player_weapon_swap");
            if (mod.UI != null) mod.UI.ShowNotification("WEAPON: " + weapon.ToString().ToUpperInvariant());
            if (mod.EnableDiagnostics.Value) mod.Log("CH_WEAPON_SELECTED " + weapon);
        }

        internal void TryShoot(HeroController h)
        {
            if (mod.Parry?.IsFrozen == true || (weapon == Weapon.Charge && !chargeRelease)) return;
            if (!ModEntry.Applies(h) || Time.time < nextShot || !h.acceptingInput || h.controlReqlinquished ||
                GameManager.instance == null || GameManager.instance.isPaused)
                return;

            var s = h.cState;
            if (s == null || s.transitioning || s.dead || s.hazardDeath || s.hazardRespawning ||
                s.casting || s.recoiling || s.recoilFrozen || s.superDashing || !mod.Host.CanAttack(h))
                return;

            if (mod.Host.BodyCollider == null) return;

            int required = weapon == Weapon.Spread ? 5 : weapon == Weapon.Converge || weapon == Weapon.TwistUp ? 3 : 1;
            if (!mod.Pool.HasCapacity(required) ||
                !mod.Visual.TryPrepareEmission(ModEntry.Aim(h), out Vector3 muzzle, out Vector2 dir)) return;
            Vector3 pos = CupheadCombatSystem.ClipMuzzle(mod.Host.BodyCollider.bounds.center, muzzle, out Collider2D obstruction);

            float k = mod.MotionScale;
            float cadence = 0.15f;
            int activeBefore = mod.Pool.ActiveCount;

            switch (weapon)
            {
                case Weapon.Spread:
                    cadence = BallisticRules.SpreadCadence;
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, i * 15f) * (Vector3)dir);
                        CupheadBullet.Spawn(mod, h, pos, d, 2, 2250f * k, 375f * k, false, "Spread", muzzleObstruction: obstruction);
                    }
                    break;

                case Weapon.Chaser:
                    cadence = 0.15f;
                    Vector2 varied = (Vector2)(Quaternion.Euler(0, 0, UnityEngine.Random.Range(-5f, 5f)) * (Vector3)dir);
                    float homingSpeed = 1000f * k;
                    CupheadBullet.Spawn(mod, h, pos, varied, 3, homingSpeed, homingSpeed * 2.5f, true, "Chaser", muzzleObstruction: obstruction);
                    break;

                case Weapon.Roundabout:
                    cadence = 0.25f;
                    int index = roundaboutIndex++ & 3;
                    CupheadBullet.Spawn(mod, h, pos, dir, 5, 1400f * k, 30f, false, "Roundabout", false, RoundaboutTurn[index] * k, RoundaboutLateral[index] * k, muzzleObstruction: obstruction);
                    break;

                case Weapon.Lobber:
                    cadence = 0.33f;
                    float lobAngle = Mathf.Abs(dir.y) < 0.1f ? 22.5f * Mathf.Sign(dir.x) :
                                     (dir.y < -0.1f && Mathf.Abs(dir.x) > 0.1f ? 10f * Mathf.Sign(dir.x) : 0f);
                    Vector2 lob = (Vector2)(Quaternion.Euler(0, 0, lobAngle) * (Vector3)dir);
                    CupheadBullet.Spawn(mod, h, pos, lob, 7, 1200f * k, 30f, false, "Lobber", muzzleObstruction: obstruction);
                    break;

                case Weapon.Charge:
                    cadence = 0.25f;
                    bool full = chargeDuration >= 1f;
                    CupheadBullet.Spawn(mod, h, pos, dir, full ? 28 : 4, (full ? 1300f : 1050f) * k, 30f, false, full ? "ChargeFull" : "Charge", muzzleObstruction: obstruction);
                    break;

                case Weapon.Crackshot:
                    cadence = BallisticRules.CrackshotCadence;
                    CupheadBullet.Spawn(mod, h, pos, dir, 5, 1050f * k, 30f, false, "Crackshot", false,
                        BallisticRules.CrackshotSplitPixels * k, BallisticRules.CrackshotCometPixelsPerSecond * k, muzzleObstruction: obstruction);
                    break;

                case Weapon.Converge:
                    cadence = 0.22f;
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, i * 25f) * (Vector3)dir);
                        CupheadBullet.Spawn(mod, h, pos, d, 2, 1800f * k, Mathf.Min(30f, (2000f - 20f * (i + 2)) * k), false, "Converge", muzzleObstruction: obstruction);
                    }
                    break;

                case Weapon.TwistUp:
                    cadence = 0.20f;
                    float facingSign = MuzzleRules.FacesRight(dir.x, h.cState.facingRight) ? 1f : -1f;
                    for (int i = 0; i < 3; i++)
                    {
                        CupheadBullet.Spawn(mod, h, pos, new Vector2(facingSign, 0), 2, TwistUpHorizontal[i] * k, 30f, false, "TwistUp", false, TwistUpRamp[i], muzzleObstruction: obstruction);
                    }
                    break;

                default: // Peashooter
                    cadence = BallisticRules.PeashooterCadence;
                    CupheadBullet.Spawn(mod, h, pos, dir, BallisticRules.PeashooterDamage, 2250f * k,
                        BallisticRules.PeashooterRange, false, "Peashooter", muzzleObstruction: obstruction);
                    break;
            }

            int spawned = mod.Pool.ActiveCount - activeBefore;
            if (spawned <= 0) return;
            string shotWeapon = WeaponNames[(int)weapon];
            ShowMuzzle(shotWeapon, pos, dir, false);
            if (weapon == Weapon.Charge) CupheadAudioSystem.ReleaseCharge(chargeDuration >= 1f);
            else if (weapon == Weapon.Peashooter || weapon == Weapon.Spread || weapon == Weapon.Chaser || weapon == Weapon.TwistUp)
                CupheadAudioSystem.StartFiringLoop(shotWeapon);
            else CupheadAudioSystem.PlayWeaponFire(shotWeapon);
            lastShot = Time.time;
            nextShot = lastShot + cadence;
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveShot(shotWeapon, lastShot, cadence, spawned);
#endif
            mod.Host.ClearAttackQueue(h);

            if (mod.EnableDiagnostics.Value && (++shots <= 12 || shots % 25 == 0))
            {
                mod.Log("CH_SHOT count=" + shots + " weapon=" + weapon + " dir=" + dir);
            }
        }

        internal void TriggerEXShot(HeroController h)
        {
            if (!ModEntry.Applies(h) || mod.Inputs == null || !mod.Inputs.IsInputAllowed() || h.cState.casting ||
                h.cState.recoiling || h.cState.recoilFrozen || mod.Parry?.IsFrozen == true ||
                h.cState.focusing || h.cState.superDashing || mod.Super == null) return;

            var collider = mod.Host.BodyCollider;
            int required = weapon == Weapon.Spread ? 8 : weapon == Weapon.Chaser ? 4 : 1;
            if (collider == null || mod.Pool == null || !mod.Pool.HasCapacity(required) || !mod.Super.CanUseEX()) return;

            bool centered = weapon == Weapon.Spread || weapon == Weapon.Chaser || weapon == Weapon.Charge;
            if (!mod.Visual.TryPrepareEmission(ModEntry.Aim(h), out Vector3 muzzle, out Vector2 dir)) return;
            Collider2D obstruction = null;
            Vector3 pos = centered ? collider.bounds.center : CupheadCombatSystem.ClipMuzzle(collider.bounds.center, muzzle, out obstruction);

            float k = mod.MotionScale;
            int activeBefore = mod.Pool.ActiveCount;
            switch (weapon)
            {
                case Weapon.Spread:
                    // Spread EX: 8-way radial blast (360 degrees, 45 degree intervals)
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f * Mathf.Deg2Rad;
                        Vector2 blastDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(mod, h, pos, blastDir, 4,
                            BallisticRules.SpreadExSpeedPixels * k, 18f, false, "Spread", true, muzzleObstruction: obstruction);
                    }
                    break;

                case Weapon.Chaser:
                    // Launch the previous orbit before placing its replacement.
                    mod.Pool.ReleaseChaserOrbit(h);
                    float baseAngle = Mathf.Atan2(dir.y, dir.x);
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = baseAngle + (i * 90f * Mathf.Deg2Rad);
                        Vector2 swirlDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(mod, h, pos, swirlDir, 7, BallisticRules.ChaserExSpeedPixels * k, 25f, false, "Chaser", true, muzzleObstruction: obstruction);
                    }
                    break;

                case Weapon.Roundabout:
                    // Roundabout EX: Jumbo Rebound (large piercing projectile)
                    CupheadBullet.Spawn(mod, h, pos, dir, 5, 1000f * k, 30f, false, "Roundabout", true, 0.4f, muzzleObstruction: obstruction);
                    break;

                case Weapon.Lobber:
                    // Lobber EX: Kaboob heavy bouncing explosive orb
                    CupheadBullet.Spawn(mod, h, pos, dir, 28, 1600f * k, 25f, false, "Lobber", true, muzzleObstruction: obstruction);
                    break;

                case Weapon.Charge:
                    // Radial Barrage applies once around the hero.
                    CupheadBullet.Spawn(mod, h, pos, dir, 26, 0f, BallisticRules.ChargeExRadiusPixels * k,
                        false, "ChargeFull", true, muzzleObstruction: obstruction);
                    break;

                case Weapon.Crackshot:
                    // The P. Turret deploys, then fires separately from its anchored position.
                    CupheadBullet.Spawn(mod, h, pos, dir, BallisticRules.TurretParryDamage, 950f * k, 25f, false, "Crackshot", true,
                        BallisticRules.CrackshotSplitPixels * k, BallisticRules.TurretProjectileSpeedPixels * k, muzzleObstruction: obstruction);
                    break;

                case Weapon.Converge:
                    CupheadBullet.Spawn(mod, h, pos, dir, BallisticRules.ConvergeExDamage, 0f, 28f,
                        false, "Converge", true, muzzleObstruction: obstruction);
                    break;

                case Weapon.TwistUp:
                    // TwistUp EX: Cyclone Up ascending tornado
                    CupheadBullet.Spawn(mod, h, pos, dir, 8, 1100f * k, 25f, false, "TwistUp", true, muzzleObstruction: obstruction);
                    break;

                case Weapon.Peashooter:
                default:
                    // Peashooter EX: Mega Peashot (high speed, 25 damage, multi-pierce)
                    CupheadBullet.Spawn(mod, h, pos, dir, BallisticRules.PeashooterExMaxDamage,
                        BallisticRules.PeashooterExSpeedPixels * k, 30f, false, "Peashooter", true, muzzleObstruction: obstruction);
                    break;
            }

            if (mod.Pool.ActiveCount == activeBefore || !mod.Super.ConsumeEXCard()) return;
            mod.Parry?.InterruptByAction();
            lastShot = Time.time;
            string shotWeapon = WeaponNames[(int)weapon];
            if (!centered) ShowMuzzle(shotWeapon, pos, dir, true);
            CupheadAudioSystem.PlayEX(shotWeapon);
            if (mod.EnableDiagnostics.Value) mod.Log("CH_EX_TRIGGERED weapon=" + weapon + " cardsRemaining=" + mod.Super.Cards);
        }

        private void ShowMuzzle(string shotWeapon, Vector3 point, Vector2 dir, bool ex)
        {
            float extent = ex ? ScaleSystem.MuzzleFlashEXWorldSize : ScaleSystem.MuzzleFlashWorldSize;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            mod.Effects.Spawn(point, mod.Atlas.MuzzleFlash(shotWeapon), angle, extent, false);
        }

        internal void HandleAttackInput(HeroController h, bool isHeld)
        {
            if (!ModEntry.Applies(h)) return;

            if (h.cState == null) return;
            bool eligible = h.acceptingInput && !h.controlReqlinquished && GameManager.instance != null &&
                            !GameManager.instance.isPaused && !h.cState.dead && !h.cState.transitioning &&
                            !h.cState.hazardDeath && !h.cState.hazardRespawning && !h.cState.casting &&
                            !h.cState.focusing && !h.cState.superDashing;

            if (!eligible)
            {
                charging = false;
                CupheadAudioSystem.StopFiringLoop();
                return;
            }

            if (weapon == Weapon.Charge)
            {
                if (isHeld)
                {
                    lastHeld = Time.time;
                    if (!charging)
                    {
                        charging = true;
                        chargeStarted = Time.time;
                        CupheadAudioSystem.StartCharge();
                    }
                    else if (Time.time - chargeStarted >= 1.0f)
                    {
                        CupheadAudioSystem.ChargeReady();
                    }
                }
                else if (charging)
                {
                    charging = false;
                    chargeDuration = Time.time - chargeStarted;
                    chargeRelease = true;
                    try { TryShoot(h); }
                    finally { chargeRelease = false; }
                }
                return;
            }

            if (isHeld)
            {
                lastHeld = Time.time;
                TryShoot(h);
            }
            else
            {
                CupheadAudioSystem.StopFiringLoop();
            }
        }
    }
}
