using System;
using UnityEngine;
using Weapon = CupheadHallownest.ModEntry.Weapon;
using Aim = CupheadHallownest.CupheadInputController.Aim;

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
        private float lastHeldFrame = -100f;

        private Weapon weapon = Weapon.Peashooter;
        private static readonly string[] WeaponNames = Enum.GetNames(typeof(Weapon));
        internal Weapon CurrentWeapon => weapon;
        private WeaponProfile Profile => WeaponProfiles.At((int)weapon);
        internal float CurrentCadence => weapon == Weapon.Chaser ? BallisticRules.ChaserCadence(chaserLockRatio) : Profile.Cadence;
        internal bool Shooting => Time.time - lastHeld < .18f || Time.time - lastShot < CurrentCadence + .05f;

        private bool charging, chargeRelease;
        private float chargeStarted, chargeDuration;
        private int roundaboutIndex;
        private int peaArtCycle, convergeArtCycle, twistUpArtCycle;
        private int exDustCycle;
        private float convergeAngle = WeaponProfiles.ConvergeFanDegrees;
        private float lastConvergeTime;
        private bool convergeLocked;
        private float chaserLockRatio;
        private float lastChaserLockTime;
        private readonly (CupheadBullet Bullet, int ProjectileId)[] volley =
            new (CupheadBullet, int)[WeaponProfiles.At((int)Weapon.Spread).EX.Count];
        private int volleyCount;
        private bool launchingVolley;

        internal void Suspend()
        {
            charging = chargeRelease = false;
            lastShot = lastHeld = lastHeldFrame = -100f;
            chaserLockRatio = 0f;
            lastChaserLockTime = Time.time;
            mod.Visual?.ResetEmission();
            CupheadAudioSystem.StopFiringLoop();
        }

        internal void Reset()
        {
            Suspend();
            nextShot = 0f;
            roundaboutIndex = 0;
            peaArtCycle = convergeArtCycle = twistUpArtCycle = 0;
            exDustCycle = 0;
            ResetConverge();
        }

        private void ResetConverge()
        {
            convergeAngle = WeaponProfiles.ConvergeFanDegrees;
            lastConvergeTime = Time.time;
            convergeLocked = false;
        }

        private void ResetChaserLock()
        {
            chaserLockRatio = 0f;
            lastChaserLockTime = Time.time;
        }

        private void UpdateChaser()
        {
            if (weapon != Weapon.Chaser)
            {
                chaserLockRatio = 0f;
                return;
            }
            float now = Time.time;
            float dt = Mathf.Max(0f, now - lastChaserLockTime);
            lastChaserLockTime = now;
            chaserLockRatio = BallisticRules.ChaserLockRatio(chaserLockRatio, mod.IsAimLocked, dt);
        }

        private void UpdateConverge()
        {
            if (weapon != Weapon.Converge) return;
            float now = Time.time;
            convergeAngle = BallisticRules.NarrowConverge(convergeAngle, convergeLocked, Mathf.Max(0f, now - lastConvergeTime));
            lastConvergeTime = now;
            convergeLocked = mod.IsAimLocked;
        }

        internal void CycleWeapon(bool forward = true)
        {
            int count = WeaponNames.Length;
            int delta = forward ? 1 : count - 1;
            var candidate = weapon;
            for (int i = 0; i < count; i++)
            {
                candidate = (Weapon)(((int)candidate + delta) % count);
                if (SelectWeapon(candidate, true)) return;
            }
        }

        internal bool HasWeapon(Weapon candidate) =>
            (int)candidate >= 0 && (int)candidate < WeaponNames.Length && mod.Atlas.HasWeapon(WeaponNames[(int)candidate]);

        internal bool SelectWeapon(Weapon candidate, bool notify)
        {
            if (!HasWeapon(candidate)) return false;
            if (weapon == candidate) return true;
            Suspend();
            weapon = candidate;
            nextShot = 0f;
            ResetConverge();
            ResetChaserLock();
            string name = WeaponNames[(int)weapon];
            if (notify)
            {
                CupheadAudioSystem.Play("sfx_player_weapon_swap");
                mod.UI?.ShowNotification("WEAPON: " + name.ToUpperInvariant());
            }
            if (mod.EnableDiagnostics.Value) mod.Log("CH_WEAPON_SELECTED " + name);
            return true;
        }

        internal void TryShoot(HeroController hero) => TryShoot(hero, false);

        private int shotDiagRemaining = 512;
        private int lastShotRefuseFrame = -1;
        private int lastVolleyFirstId;

        private void TryShoot(HeroController hero, bool continuous, Aim? inputAim = null)
        {
            if (launchingVolley || mod.Parry?.IsFrozen == true || (weapon == Weapon.Charge && !chargeRelease)) return;
            string refuseReason = ShootRefuseReason(hero);
            if (refuseReason != null)
            {
                chargeRelease = false;
                if (mod.EnableDiagnostics.Value && shotDiagRemaining > 0 && lastShotRefuseFrame != Time.frameCount)
                {
                    shotDiagRemaining--;
                    lastShotRefuseFrame = Time.frameCount;
                    mod.Log(FormattableString.Invariant(
                        $"SHOT_DIAG frame={Time.frameCount} id=0 canShoot=False reason={refuseReason} weapon={WeaponNames[(int)weapon]}"));
                }
                return;
            }

            UpdateConverge();
            UpdateChaser();
            var shot = Profile.Basic;
            if (Time.time < nextShot || !mod.Pool.HasCapacity(shot.Count)) return;
            bool fullCharge = weapon == Weapon.Charge && chargeDuration >= WeaponProfiles.ChargeFullSeconds;
            if (fullCharge) shot = WeaponProfiles.ChargeFull;

            Aim aim = inputAim ?? mod.Inputs.ReadAim();
            Vector3 muzzle = PrepareMuzzle(hero, aim);
            Vector3 origin = CupheadCombatSystem.ClipMuzzle(mod.Host.BodyCollider.bounds.center, muzzle, out Collider2D wall);
            if (!LaunchVolley(hero, origin, aim, wall, shot, ex: false, fullCharge: fullCharge)) return;

            chargeRelease = false;
            if (weapon == Weapon.Roundabout) roundaboutIndex++;
            if (weapon == Weapon.Peashooter) peaArtCycle = (peaArtCycle + 1) % 6;
            if (weapon == Weapon.Converge) convergeArtCycle = (convergeArtCycle + 1) % 3;
            if (weapon == Weapon.TwistUp) twistUpArtCycle = (twistUpArtCycle + 1) % 3;
            string name = WeaponNames[(int)weapon];
            lastShot = Time.time;
            nextShot = WeaponProfiles.NextShot(lastShot, nextShot, CurrentCadence, Time.deltaTime, continuous);
            ShowMuzzle(fullCharge ? "ChargeFull" : name, origin, aim.Direction);
            if (weapon == Weapon.Charge) CupheadAudioSystem.ReleaseCharge(fullCharge);
            else if (weapon == Weapon.Peashooter || weapon == Weapon.Spread || weapon == Weapon.Chaser || weapon == Weapon.TwistUp)
                CupheadAudioSystem.StartFiringLoop(name);
            else CupheadAudioSystem.PlayWeaponFire(name);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveShot(name, lastShot, CurrentCadence, shot.Count);
#endif
            mod.Host.ClearAttackQueue(hero);
            if (mod.EnableDiagnostics.Value && shotDiagRemaining > 0)
            {
                shotDiagRemaining--;
                mod.Log(FormattableString.Invariant(
                    $"SHOT_DIAG frame={Time.frameCount} id={lastVolleyFirstId} canShoot=True weapon={name} dir=({aim.Direction.x:F2},{aim.Direction.y:F2}) muzzleBefore=({muzzle.x:F3},{muzzle.y:F3}) muzzleAfter=({origin.x:F3},{origin.y:F3}) clipped={wall != null}"));
            }
            if (mod.EnableDiagnostics.Value && (++shots <= 12 || shots % 25 == 0))
                mod.Log("CH_SHOT count=" + shots + " weapon=" + name + " dir=" + aim.Direction);
        }

        private bool CanShoot(HeroController h) => ShootRefuseReason(h) == null;

        private string ShootRefuseReason(HeroController h)
        {
            if (!ModEntry.Applies(h)) return "not_applied";
            if (mod.Inputs?.IsInputAllowed() != true) return "input_disallowed";
            if (mod.Host.BodyCollider == null) return "no_collider";
            if (mod.Parry?.IsFrozen == true) return "parry_frozen";
            if (mod.Super?.BlocksWeaponEmission == true) return "super_blocks";
            var s = h.cState;
            if (s.casting) return "casting";
            if (s.focusing) return "focusing";
            if (s.recoiling || s.recoilFrozen) return "recoiling";
            if (s.dashing || s.shadowDashing || s.superDashing) return "dashing";
            if (s.wallSliding) return "wall_sliding";
            if (s.swimming || s.inAcid) return "swimming_or_acid";
            if (h.hero_state == GlobalEnums.ActorStates.hard_landing) return "hard_landing";
            return null;
        }

        internal void TriggerEXShot(HeroController h, Aim? inputAim = null)
        {
            if (launchingVolley || !CanShoot(h) || mod.Super == null) return;

            var collider = mod.Host.BodyCollider;
            var shot = Profile.EX;
            if (collider == null || mod.Pool == null || !mod.Pool.HasCapacity(shot.Count) || !mod.Super.CanUseEX()) return;
            Aim aim = inputAim ?? mod.Inputs.ReadAim();
            Vector3 muzzle = PrepareMuzzle(h, aim);
            Vector2 dir = aim.Direction;

            bool centered = weapon == Weapon.Spread || weapon == Weapon.Chaser || weapon == Weapon.Charge;
            Collider2D wall = null;
            Vector3 origin = centered ? collider.bounds.center : CupheadCombatSystem.ClipMuzzle(collider.bounds.center, muzzle, out wall);
            Vector3 dustOrigin = centered ? muzzle : origin;
            if (weapon == Weapon.Charge)
            {
                float offset = WeaponProfiles.ChargeExOffsetPixels * mod.MotionScale;
                Vector3 forward = origin + (Vector3)(dir * offset);
                var shifted = CupheadCombatSystem.ClipMuzzle(origin, forward, out wall);
                if (wall == null) origin = shifted;
                wall = null;
            }
            if (weapon == Weapon.Converge)
            {
                if (wall != null) origin = collider.bounds.center;
                else origin = CupheadCombatSystem.ClipMuzzle(origin,
                    origin + (Vector3)(dir * (WeaponProfiles.ConvergeExOffsetPixels * mod.MotionScale)), out _);
                wall = null;
            }
            if (!LaunchVolley(h, origin, aim, wall, shot, ex: true, fullCharge: false)) return;

            if (weapon == Weapon.Charge) charging = chargeRelease = false;
            mod.Parry?.InterruptByAction();
            lastShot = Time.time;
            string name = WeaponNames[(int)weapon];
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            mod.Effects.Spawn(dustOrigin - (Vector3)(dir * (15f * mod.VisualScale)), mod.Atlas.WeaponExDust(exDustCycle),
                angle, ScaleSystem.MuzzleFlashEXWorldSize, false, origin: "weapon-ex-dust");
            exDustCycle = (exDustCycle + 1) % 3;
            CupheadAudioSystem.PlayEX(name);
            if (mod.EnableDiagnostics.Value) mod.Log("CH_EX_TRIGGERED weapon=" + name + " cardsRemaining=" + mod.Super.Cards);
        }

        private bool LaunchVolley(HeroController hero, Vector3 origin, Aim aim, Collider2D wall,
                                  ShotProfile shot, bool ex, bool fullCharge)
        {
            var pool = mod.Pool;
            var selected = weapon;
            bool committed = false;
            launchingVolley = true;
            try
            {
                for (int lane = 0; lane < shot.Count; lane++)
                {
                    if (!SpawnLane(hero, origin, aim, wall, shot, ex, fullCharge, lane)) return false;
                    if (weapon != selected || mod.Pool != pool) return false;
                }
                for (int i = 0; i < volleyCount; i++)
                    if (!volley[i].Bullet.IsCurrent(volley[i].ProjectileId)) return false;

                if (ex && !mod.Super.ConsumeEXCard()) return false;
                committed = true;
                lastVolleyFirstId = volleyCount > 0 ? volley[0].ProjectileId : 0;
                if (ex && weapon == Weapon.Chaser)
                {
                    // A failed volley leaves the previous orbit and the card intact.
                    pool.ReleaseChaserOrbit(hero);
                    for (int i = 0; i < volleyCount; i++) volley[i].Bullet.ArmOrbit(hero);
                }
                else if (ex && weapon == Weapon.Crackshot)
                    pool.ReplaceTurret(hero, volley[0].Bullet, aim.Direction);
                return true;
            }
            finally
            {
                try
                {
                    if (!committed)
                        for (int i = 0; i < volleyCount; i++)
                        {
                            var shotRental = volley[i];
                            if (shotRental.Bullet.IsCurrent(shotRental.ProjectileId)) pool.Despawn(shotRental.Bullet);
                        }
                }
                finally
                {
                    Array.Clear(volley, 0, volleyCount);
                    volleyCount = 0;
                    launchingVolley = false;
                }
                if (!committed) mod.Visual?.ResetEmission();
            }
        }

        private bool SpawnLane(HeroController hero, Vector3 origin, Aim shotAim, Collider2D wall,
                               ShotProfile shot, bool ex, bool fullCharge, int lane)
        {
            Vector2 aim = shotAim.Direction;
            int artVariant = 0;
            if (!ex)
            {
                if (weapon == Weapon.Peashooter) artVariant = peaArtCycle;
                else if (weapon == Weapon.Converge) artVariant = (convergeArtCycle + lane + 1) % 3;
                else if (weapon == Weapon.TwistUp) artVariant = (twistUpArtCycle + lane + 1) % 3;
            }
            float scale = mod.MotionScale;
            float speed = shot.SpeedPixels * scale;
            float range = shot.Range(scale);
            string art = WeaponNames[(int)weapon];
            bool homing = !ex && weapon == Weapon.Chaser;
            float optionA = 0f;
            float optionB = 0f;
            switch (weapon)
            {
                case Weapon.Spread:
                    if (ex)
                    {
                        aim = Rotate(Vector2.right, lane * (360f / shot.Count));
                    }
                    else
                    {
                        aim = Rotate(aim, (lane - 2) * (WeaponProfiles.SpreadConeDegrees / (shot.Count - 1)));
                        speed *= WeaponProfiles.SpreadSpeedRatio(lane);
                        range -= Math.Abs(lane - 2) * 20f * scale;
                        optionA = Math.Abs(lane - 2);
                    }
                    break;
                case Weapon.Chaser:
                    aim = Rotate(aim, ex ? lane * (360f / shot.Count) :
                        UnityEngine.Random.Range(-WeaponProfiles.ChaserJitterDegrees, WeaponProfiles.ChaserJitterDegrees));
                    if (!ex)
                    {
                        float variation = WeaponProfiles.ChaserSpeedVariationPixels;
                        speed += UnityEngine.Random.Range(-variation, variation) * scale;
                        range = speed * WeaponProfiles.ChaserFlightSeconds;
                    }
                    break;
                case Weapon.Roundabout:
                    optionA = (ex ? WeaponProfiles.RoundaboutExForwardPixels :
                        WeaponProfiles.RoundaboutTurnPixels(roundaboutIndex)) * scale;
                    optionB = (ex ? WeaponProfiles.RoundaboutExLateralPixels :
                        WeaponProfiles.RoundaboutLateralPixels(roundaboutIndex)) * scale;
                    break;
                case Weapon.Lobber:
                    float lobAngle = Mathf.Abs(aim.y) < .1f ? 22.5f * Mathf.Sign(aim.x) :
                        aim.y < -.1f && Mathf.Abs(aim.x) > .1f ? 10f * Mathf.Sign(aim.x) : 0f;
                    aim = Rotate(aim, lobAngle);
                    break;
                case Weapon.Charge:
                    if (ex || fullCharge) art = "ChargeFull";
                    break;
                case Weapon.Crackshot:
                    optionA = (ex ? WeaponProfiles.TurretLaunchPixels : WeaponProfiles.CrackshotSplitPixels) * scale;
                    optionB = (ex ? WeaponProfiles.TurretProjectileSpeed : WeaponProfiles.CrackshotCometSpeed) * scale;
                    break;
                case Weapon.Converge:
                    if (!ex) aim = Rotate(aim, (lane - 1) * convergeAngle);
                    break;
                case Weapon.TwistUp:
                    if (!ex)
                    {
                        speed = WeaponProfiles.TwistSpeed(lane) * scale;
                        optionA = WeaponProfiles.TwistRamp(lane);
                    }
                    else
                    {
                        origin = CupheadCombatSystem.ClipMuzzle(origin, origin + (Vector3)(aim * (120f * scale)),
                            out var cycloneWall);
                        if (wall == null) wall = cycloneWall;
                    }
                    break;
            }

            int damage = !ex && weapon == Weapon.Charge
                ? WeaponProfiles.ChargeDamage(shot, mod.UseOriginalChargeDamage.Value) : shot.HostDamage;
            var bullet = CupheadBullet.SpawnPooled(mod, hero, origin, aim, damage, speed, range, homing, art,
                ex, optionA, optionB, wall, deferOrbit: ex && weapon == Weapon.Chaser,
                originalMilliDamage: mod.DamageProfile.Value == WeaponDamageProfile.OriginalCuphead
                    ? WeaponProfiles.ToMilliDamage(shot.OriginalDamage) : 0, aimFacingRight: shotAim.FacingRight, artVariant: artVariant);
            if (bullet == null) return false;
            volley[volleyCount++] = (bullet, bullet.ProjectileId);
            return true;
        }

        private Vector3 PrepareMuzzle(HeroController hero, Aim aim)
        {
            // Let the AGY controller place the authored muzzle and notify the pose when possible.
            // A missing or temporarily unavailable pose cannot veto a mechanically legal volley.
            if (mod.Visual != null && mod.Visual.TryPrepareEmission(aim, out Vector3 muzzle)) return muzzle;

            bool moving = Mathf.Abs(hero.move_input) > .05f;
            var pose = aim.EmissionPose(moving);
            var bounds = mod.Host.BodyCollider.bounds;
            float scale = mod.Visual?.PixelScale ?? mod.VisualScale;
            return new Vector3(bounds.center.x + (aim.FacingRight ? pose.X : -pose.X) * scale,
                bounds.min.y + pose.Y * scale, hero.transform.position.z);
        }

        private static Vector2 Rotate(Vector2 dir, float angle) =>
            (Vector2)(Quaternion.Euler(0f, 0f, angle) * (Vector3)dir);

        private void ShowMuzzle(string shotWeapon, Vector3 point, Vector2 dir)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float frameRate = shotWeapon == "Peashooter" || shotWeapon == "Spread" || shotWeapon == "Roundabout" ||
                shotWeapon == "Lobber" || shotWeapon == "Charge" ? 20f : 24f;
            mod.Effects.Spawn(point, mod.Atlas.MuzzleFlash(shotWeapon), angle, ScaleSystem.MuzzleFlashWorldSize,
                false, frameRate: frameRate);
        }

        internal void HandleAttackInput(HeroController h, bool isHeld, Aim? inputAim = null)
        {
            if (!ModEntry.Applies(h) || h.cState == null) return;

            bool eligible = h.acceptingInput && !h.controlReqlinquished && GameManager.instance != null &&
                            !GameManager.instance.isPaused && !h.cState.dead && !h.cState.transitioning &&
                            !h.cState.hazardDeath && !h.cState.hazardRespawning && !h.cState.casting &&
                            !h.cState.focusing && !h.cState.superDashing;

            if (!eligible)
            {
                Suspend();
                return;
            }

            UpdateConverge();
            UpdateChaser();
            if (weapon == Weapon.Charge)
            {
                if (isHeld)
                {
                    lastHeld = Time.time;
                    if (!charging)
                    {
                        chargeRelease = false;
                        charging = true;
                        chargeStarted = Time.time;
                        CupheadAudioSystem.StartCharge();
                    }
                    else if (Time.time - chargeStarted >= WeaponProfiles.ChargeFullSeconds)
                        CupheadAudioSystem.ChargeReady();
                    return;
                }
                if (charging)
                {
                    charging = false;
                    chargeDuration = Time.time - chargeStarted;
                    chargeRelease = true;
                }
                TryShoot(h, false, inputAim);
                return;
            }

            if (isHeld)
            {
                float now = Time.time;
                bool continuous = now - lastHeldFrame <= Time.deltaTime * 1.01f;
                lastHeld = lastHeldFrame = now;
                TryShoot(h, continuous, inputAim);
            }
            else
            {
                if (weapon == Weapon.Chaser && lastHeldFrame >= 0f) mod.Pool.ReleaseChaserOrbit(h);
                lastHeldFrame = -100f;
                CupheadAudioSystem.StopFiringLoop();
            }
        }
    }
}
