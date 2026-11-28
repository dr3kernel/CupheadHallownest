using System;
using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class CupheadAnimationSystem : IDisposable
    {
        private readonly HeroController hero;
        private readonly ModEntry mod;
        private readonly MeshRenderer original;
        private readonly bool originalForceRenderingOff;
        private readonly GameObject child;
        private readonly SpriteRenderer replacement;
        private float healerFlashAt = -1f;
        private readonly Rigidbody2D body;
        private HeroAnimationController animCtrl;
        private readonly float scale;
        private Vector3 baseOffset;
        private readonly Collider2D bodyCollider;
        private bool anchoredToBody;
        private readonly float feetInSprite;
        internal float PixelScale { get; }
        internal Vector3 VisualFeet => child.transform.TransformPoint(0f, feetInSprite, 0f);
        internal Vector3 ParryVisualCenter => VisualFeet + Vector3.up * ParryGeometry.CenterHeight(PixelScale);
        internal void QueueHealerFlash() => healerFlashAt = Time.time + .50f;
        internal bool FacingRight { get; private set; }
        internal bool HasRenderer => child != null && replacement != null;
        internal int SortingLayerId => replacement.sortingLayerID;
        internal int SortingOrder => replacement.sortingOrder;

        private readonly ParryFrameLatch parryFrame = new ParryFrameLatch();
        private readonly AnimationBank.Clip parryClip;
        private string parryPose = "parry";
        private int parryStartedFrame = -1;

        private string state;
        private AnimationBank.Clip clip;
        private float elapsed;
        private bool loop, moving, cinematicDropSeen, hardLandingPlayed, powerupPlayed;
        private int emissionFrame = -1;
        private MuzzleRules.Pose firePose;
        private float fireUntil = -100f;
        private Vector2 fireDirection;
        private bool pendingSaveLoadIntro, playingSaveLoadIntro;
        private bool observedBench;
        private string dashPose;
        private float dashStartedAt;
        private bool dashSmokeSpawned;
        private bool lastVisible = true;
        private Vector3 deathGhostOrigin;
        private float deathGhostStartedAt;
        private int stateChanges;

        private bool customStateActive = false;
        private string customStateName = "";
        private bool customStateLoop = false;
#if ATHENA_VERIFICATION
        internal bool IsCupheadDisplayed => replacement != null && replacement.enabled && replacement.sprite != null &&
                                            replacement.gameObject.activeInHierarchy && original != null && original.forceRenderingOff;
#endif
        internal bool HasCustomState => customStateActive;

        internal CupheadAnimationSystem(HeroController h, ModEntry m)
        {
            hero = h;
            mod = m;
            parryClip = m.Animations.Get("parry");
            body = h.GetComponent<Rigidbody2D>();
            bodyCollider = h.GetComponent<Collider2D>();
            animCtrl = h.GetComponent<HeroAnimationController>();
            original = h.GetComponent<MeshRenderer>();
            if (original == null) throw new MissingComponentException("Hero MeshRenderer not found.");
            originalForceRenderingOff = original.forceRenderingOff;

            child = new GameObject("CH_OriginalCuphead");

            try
            {
                child.transform.SetParent(h.transform, false);
                replacement = child.AddComponent<SpriteRenderer>();

                MatchNativeSorting();

                SetState("idle", true);
                var idle = clip.Frames[0];
                var vertices = idle.vertices;
                Vector2 low = idle.bounds.min, high = idle.bounds.max;
                if (vertices != null && vertices.Length > 2)
                {
                    low = high = vertices[0];
                    foreach (var v in vertices)
                    {
                        low = Vector2.Min(low, v);
                        high = Vector2.Max(high, v);
                    }
                }
                float vertexHeight = Mathf.Max(high.y - low.y, 0.01f);

                // Deterministic target height of 1.50 units matching the Knight's standard world scale
                const float TargetWorldHeight = 1.50f;
                float heightMultiplier = Mathf.Clamp(mod.VisualSize.Value, 0.25f, 4f);

                if (vertexHeight * idle.pixelsPerUnit > 10f && vertexHeight * idle.pixelsPerUnit < 300f)
                {
                    scale = (TargetWorldHeight * heightMultiplier) / vertexHeight;
                }
                else
                {
                    // Canonical BaseVisualScale: 1.50 / 128.423 = 0.01168014f
                    scale = ScaleSystem.BaseVisualScale * idle.pixelsPerUnit * heightMultiplier;
                }

                var bounds = original.bounds;
                var bodyBounds = bodyCollider != null ? bodyCollider.bounds : default;
                anchoredToBody = bodyBounds.size.y > 0f;
                float centerX = anchoredToBody ? bodyBounds.center.x : h.transform.position.x;
                float groundY = anchoredToBody ? bodyBounds.min.y :
                    bounds.size.y > 0.5f ? bounds.min.y : h.transform.position.y - 0.70f;
                feetInSprite = low.y;
                PixelScale = scale / idle.pixelsPerUnit;
                var pivot = new Vector3(centerX, groundY - low.y * scale + mod.VisualY.Value,
                    bounds.size.y > 0f ? bounds.center.z : h.transform.position.z);
                baseOffset = h.transform.InverseTransformPoint(pivot);
                child.transform.localPosition = baseOffset;

                // Hide the Knight mesh renderer
                SuppressHostRenderer();

                Tick();
                mod.LogVisual("VISUAL_READY scale=" + scale + " offset=" + baseOffset + " idle=" + idle.name);
            }
            catch
            {
                if (child != null) UnityEngine.Object.Destroy(child);
                if (original != null) original.forceRenderingOff = originalForceRenderingOff;
                throw;
            }
        }

        public void PlayCustomState(string customClipName, bool repeats)
        {
            if (parryFrame.Frozen || !HasRenderer) return;
            ResetEmission();
            customStateActive = true;
            customStateName = customClipName;
            customStateLoop = repeats;
            SetState(customClipName, repeats, true);
        }

        public void RestoreDefaultState()
        {
            ResetEmission();
            customStateActive = false;
            customStateName = "";
            if (HasRenderer) SetState("idle", true, true);
        }

        private static bool RunState(string name)
        {
            return name != null && name.StartsWith("run", StringComparison.Ordinal);
        }

        internal void HoldParryFrame()
        {
            int index = state == parryPose ? clip.SampleIndex(elapsed) : 0;
            parryFrame.Hold(index, FacingRight);
            PresentFrame(clip.Sample(elapsed));
            mod.TraceParryFrame("freeze", index, replacement.sprite, FacingRight);
        }

        internal void ReleaseParryFrame()
        {
            if (!parryFrame.Frozen) return;
            parryFrame.Release();
            if (!HasRenderer) return;
            PresentFrame(clip.Sample(elapsed));
            mod.TraceParryFrame("release", clip.SampleIndex(elapsed), replacement.sprite, FacingRight);
        }

        internal void RestartParryPose(string pose)
        {
            parryPose = pose;
            parryStartedFrame = Time.frameCount;
            playingSaveLoadIntro = false;
            if (!customStateActive) SetState(pose, false, true);
        }

        private void PresentFrame(Sprite sprite)
        {
            Sprite frame = state == "parry_axe" && parryFrame.Frozen ? clip.Frames[parryFrame.FrozenIndex] :
                parryFrame.Select(sprite, mod.Animations.PinkParryFrames, parryClip.Frames);
            if (replacement.sprite != frame) replacement.sprite = frame;
        }

        private void SetState(string name, bool repeats, bool restart = false)
        {
            if (parryFrame.Frozen || (name == state && loop == repeats && !restart)) return;

            bool preserve = RunState(state) && RunState(name) && clip != null;
            float oldPhase = preserve ? Mathf.Repeat(elapsed, clip.Duration) / clip.Duration : 0f;

            clip = mod.Animations.Get(name);
            state = name;
            if (name == "death_ghost")
            {
                deathGhostOrigin = child.transform.position;
                deathGhostStartedAt = Time.time;
            }
            if (name == "death_start" || (name == "death_ghost" && !mod.Animations.HasClip("death_start")))
            {
                CupheadAudioSystem.StopFiringLoop();
                CupheadAudioSystem.PlayVariation("sfx_player_death");
            }
#if ATHENA_VERIFICATION
            AthenaProbe.ObservePose(name, clip.Frames?.Length ?? 0);
#endif
            loop = repeats;
            elapsed = oldPhase * clip.Duration;
            if (clip.Frames != null && clip.Frames.Length > 0)
            {
                PresentFrame(clip.Sample(elapsed));
            }

            if (++stateChanges <= 100 || stateChanges % 50 == 0)
            {
                mod.LogVisual("KEYFRAME_STATE " + name + " frames=" + (clip.Frames != null ? clip.Frames.Length : 0) + " duration=" + clip.Duration + " loop=" + loop);
            }
        }

        internal bool TryPrepareEmission(Vector2 direction, out Vector3 muzzle, out Vector2 heading)
        {
            muzzle = default;
            heading = direction;
            var s = hero.cState;
            if (parryFrame.Frozen || customStateActive || s == null || s.dashing || s.shadowDashing || s.superDashing ||
                s.wallSliding || s.swimming || s.inAcid || s.focusing ||
                (state == "hard_land" || state == "powerup") && elapsed < clip.Duration)
                return false;

            UpdateMoving();
            bool crouching = IsCrouching(s);
            if (crouching) heading = MuzzleRules.FacesRight(direction.x, s.facingRight) ? Vector2.right : Vector2.left;
            firePose = MuzzleRules.Resolve(heading.x, heading.y, s.onGround, moving, crouching, mod.IsAimLocked);
            bool parryOwnsPose = mod.Parry?.PoseActive == true;
            if (!parryOwnsPose && s.onGround)
            {
                bool isPoseChange = state != firePose.Clip;
                SetState(firePose.Clip, firePose.Running, !firePose.Running || isPoseChange);
            }
            var firingClip = parryOwnsPose || !s.onGround ? mod.Animations.Get(firePose.Clip) : clip;
            int index = firePose.Running ? firingClip.SampleIndex(elapsed) : firePose.EmissionIndex;
            var sprite = firingClip.Frames[index];
            if (sprite == null) return false;

            pendingSaveLoadIntro = playingSaveLoadIntro = false;
            emissionFrame = Time.frameCount;
            float cadence = mod.Weapons?.CurrentCadence ?? 0.15f;
            fireUntil = Time.time + (firePose.Running ? Mathf.Max(cadence + 0.05f, 0.15f) : Mathf.Max(firingClip.Duration, cadence));
            fireDirection = heading;
            if (!parryOwnsPose && s.onGround) PresentFrame(sprite);
            UpdateTransformAndVisibility(s, heading);
            // The atlas stores pivots in sprite-local coordinates. The renderer's
            // world transform already includes the calibrated scale, VisualY and crouch.
            // Compensate a trimmed running frame without changing other poses' shared feet datum.
            float frameFeet = firePose.Running
                ? feetInSprite + sprite.bounds.min.y - firingClip.Frames[0].bounds.min.y : feetInSprite;
            float x = MuzzleRules.ArtCoordinate(0f, firePose.X, sprite.pixelsPerUnit);
            float y = MuzzleRules.ArtCoordinate(frameFeet, firePose.Y, sprite.pixelsPerUnit);
            muzzle = replacement.transform.TransformPoint(replacement.flipX ? -x : x, y, 0f);
            mod.TraceEmission(firePose.Clip, index, sprite, muzzle, heading, scale / sprite.pixelsPerUnit, !parryOwnsPose);
            return true;
        }

        internal void QueueSaveLoadIntro() => pendingSaveLoadIntro = true;

        private bool PresentBench(HeroControllerStates s, string nativeClip)
        {
            var game = GameManager.instance;
            if (game == null || game.IsInSceneTransition || game.IsLoadingSceneTransition ||
                s.transitioning || s.dead || s.hazardDeath || s.hazardRespawning)
            {
                observedBench = false;
                return false;
            }
            bool seated = hero.playerData?.atBench == true;
            bool nativeControl = hero.controlReqlinquished || !hero.acceptingInput;
            if (!seated && (!observedBench || !nativeControl))
            {
                observedBench = false;
                return false;
            }
            if (customStateActive) RestoreDefaultState();
            if (!observedBench)
            {
                observedBench = true;
                playingSaveLoadIntro = false;
                ResetEmission();
            }
            bool sitting = seated && nativeClip == "Sit";
            bool standing = !seated && (nativeClip == "Get Off" || nativeClip == "Wake");
            SetState(sitting ? "bench_sit" : standing ? "bench_recovery" : "bench_rest", !sitting && !standing);
            if (sitting || standing)
            {
                var animator = animCtrl.animator;
                int lastFrame = (animator.CurrentClip.frames?.Length ?? 0) - 1;
                float progress = lastFrame > 0 ? Mathf.Clamp01((float)animator.CurrentFrame / lastFrame) : 1f;
                elapsed = clip.Duration * (standing ? 1f - progress : progress);
            }
            PresentFrame(clip.Sample(elapsed));
            UpdateTransformAndVisibility(s, Vector2.zero);
            return true;
        }

        internal void ResetScene()
        {
            healerFlashAt = -1f;
            pendingSaveLoadIntro = playingSaveLoadIntro = false;
            observedBench = false;
            dashPose = null;
            parryPose = "parry";
            parryStartedFrame = -1;
            cinematicDropSeen = false;
            hardLandingPlayed = false;
            powerupPlayed = false;
            moving = false;
            RestoreDefaultState();
        }

        internal void ResetEmission()
        {
            emissionFrame = -1;
            fireUntil = -100f;
        }

        private void UpdateMoving()
        {
            float vx = body != null ? Mathf.Abs(body.velocity.x) : 0f;
            bool hasMoveInput = hero != null && Mathf.Abs(hero.move_input) > 0.05f;
            moving = (hasMoveInput || vx > 0.55f) && (moving ? vx > 0.20f : vx > 0.40f);
        }

        private bool IsCrouching(HeroControllerStates s) =>
            (!s.inWalkZone || !moving) && CupheadMotor.Crouches(s.onGround, hero.move_input, hero.vertical_input, mod.IsAimLocked);

        internal void Tick()
        {
            if (hero == null || original == null || child == null || replacement == null) return;
            var s = hero.cState;
            if (s == null) return;
            bool dashing = !s.superDashing && (s.dashing || s.shadowDashing);
            if (!dashing) dashPose = null;
            if (animCtrl == null) animCtrl = hero.GetComponent<HeroAnimationController>();
            string hkAnim = animCtrl?.animator?.CurrentClip?.name ?? "";
            bool atBench = hero.playerData?.atBench == true;

            if (parryFrame.Frozen)
            {
                if (mod.Parry == null || !mod.Parry.IsFrozen)
                {
                    parryFrame.Release();
                }
                else
                {
                    PresentFrame(clip.Sample(elapsed));
                    UpdateTransformAndVisibility(s, Vector2.zero);
                    return;
                }
            }

            bool paused = GameManager.instance == null || GameManager.instance.isPaused;

            bool newParryPose = state == parryPose && parryStartedFrame == Time.frameCount;
            if (!paused && !newParryPose && clip != null &&
                (state == "idle" || emissionFrame != Time.frameCount || state == parryPose || !s.onGround))
            {
                float animSpeed = 1f;
                if (state != null && state.EndsWith("_fire", StringComparison.Ordinal) && clip.Duration > 0f)
                {
                    float currentCadence = mod.Weapons?.CurrentCadence ?? 0.15f;
                    if (currentCadence > 0.01f && currentCadence < clip.Duration)
                    {
                        animSpeed = clip.Duration / currentCadence;
                    }
                }
                elapsed += Mathf.Max(0f, Time.deltaTime * animSpeed);
                if (loop) elapsed = Mathf.Repeat(elapsed, clip.Duration);
                else elapsed = Mathf.Min(elapsed, clip.Duration);
            }

            if (PresentBench(s, hkAnim)) return;

            if (dashing && customStateActive) RestoreDefaultState();
            if (customStateActive && customStateName == "super_invincible" && elapsed >= clip.Duration)
                RestoreDefaultState();

            if (customStateActive)
            {
                PresentFrame(clip.Sample(elapsed));
                UpdateTransformAndVisibility(s, ModEntry.Aim(hero));
                return;
            }

            if (!s.onGround)
            {
                hardLandingPlayed = false;
            }

            UpdateMoving();
            bool firingPose = !paused && Time.time < fireUntil &&
                              !s.transitioning && !s.dead && !s.hazardDeath;
            bool shooting = mod.Shooting || firingPose;
            Vector2 direction = firingPose ? fireDirection : ModEntry.Aim(hero);
            bool diagonal = Mathf.Abs(direction.x) > 0.3f && Mathf.Abs(direction.y) > 0.3f;
            string suffix = diagonal ? (direction.y > 0f ? "diagonal_up" : "diagonal_down") :
                            direction.y > 0.5f ? "up" :
                            direction.y < -0.5f ? "down" : "forward";

            bool crouching = IsCrouching(s);

            bool isNativePowerup = hkAnim != "Get Off" &&
                (hkAnim.IndexOf("Get", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 hkAnim.IndexOf("Power", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!isNativePowerup)
            {
                powerupPlayed = false;
            }

            bool isDroppingCinematic = hero.transitionState == GlobalEnums.HeroTransitionState.DROPPING_DOWN ||
                                       (hero.transitionState == GlobalEnums.HeroTransitionState.ENTERING_SCENE &&
                                        hero.gatePosition == GlobalEnums.GatePosition.top);
            if (isDroppingCinematic && !s.onGround) cinematicDropSeen = true;
            bool falling = s.falling || (body != null && body.velocity.y < -0.1f) ||
                hkAnim.IndexOf("Fall", StringComparison.OrdinalIgnoreCase) >= 0;
            bool dashInProgress = dashing || s.superDashing;
            bool parry = mod.Parry != null && mod.Parry.PoseActive && !s.transitioning && !dashInProgress;

            bool isHardLanding = (hero != null && hero.hero_state == GlobalEnums.ActorStates.hard_landing) ||
                                 hkAnim.IndexOf("HardLand", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isPhysicallyGrounded = (s != null && s.onGround) || isHardLanding;

            if (!isPhysicallyGrounded)
            {
                hardLandingPlayed = false;
            }

            string airPose = ParryRules.AirPose(isDroppingCinematic, parry, s.superDashing,
                false, isPhysicallyGrounded && mod.Parry?.GroundSugarActive != true,
                s.wallSliding, falling);

            var game = GameManager.instance;
            bool introInterrupted = moving || (!mod.IsAimLocked && Mathf.Abs(hero.move_input) > 0.05f) ||
                shooting || s.jumping || s.dashing || s.shadowDashing || s.superDashing || parry ||
                s.focusing || s.casting || s.recoiling || s.recoilFrozen;
            bool canPresentIntro = !paused && s.onGround && !s.transitioning &&
                hero.transitionState == GlobalEnums.HeroTransitionState.WAITING_TO_TRANSITION &&
                hero.acceptingInput && !hero.controlReqlinquished &&
                !game.IsInSceneTransition && !game.IsLoadingSceneTransition && !atBench;

            if (s.dead || s.hazardDeath || s.hazardRespawning)
                pendingSaveLoadIntro = playingSaveLoadIntro = false;
            else if (!paused && (!canPresentIntro || introInterrupted || state != "intro"))
                playingSaveLoadIntro = false;

            bool beginIntro = pendingSaveLoadIntro && canPresentIntro && !introInterrupted;
            if (canPresentIntro) pendingSaveLoadIntro = false;

            if (s.dead)
            {
                if (state == "death_ghost" || (state == "death_start" && elapsed >= clip.Duration) ||
                    !mod.Animations.HasClip("death_start"))
                    SetState("death_ghost", true);
                else SetState("death_start", false);
            }
            else if (s.recoiling || s.recoilFrozen || s.hazardDeath)
            {
                SetState(isPhysicallyGrounded ? "hit_ground" : "hit_air", false);
            }
            else if (s.hazardRespawning || hkAnim == "Hazard Respawn" || hkAnim == "Wake Up Ground")
            {
                if (state != "hard_land") SetState("hard_land", false, true);
                else if (elapsed >= clip.Duration) SetState("idle", true);
            }
            else if (dashing)
            {
                if (dashPose == null)
                {
                    dashPose = s.onGround ? "dash_ground" : "dash_air";
                    dashStartedAt = Time.time;
                    Vector3 smokePoint = bodyCollider != null && bodyCollider.isActiveAndEnabled
                        ? bodyCollider.bounds.center : hero.transform.position;
                    dashSmokeSpawned = mod.Charms?.SpawnDashSmoke(smokePoint) == true;
                }
                SetState(dashPose, false);
                elapsed = Mathf.Clamp(Time.time - dashStartedAt, 0f, clip.Duration);
            }
            else if (playingSaveLoadIntro && (canPresentIntro || paused))
            {
                if (elapsed >= clip.Duration)
                {
                    playingSaveLoadIntro = false;
                    SetState("idle", true);
                }
            }
            else if (beginIntro)
            {
                playingSaveLoadIntro = true;
                cinematicDropSeen = false;
                SetState("intro", false, true);
            }
            else if (airPose == "parry" || airPose == "dash_air" || (!isPhysicallyGrounded && isDroppingCinematic))
            {
                SetState(airPose == "parry" ? parryPose : airPose ?? "jump_descend", airPose == "jump_descend" || s.superDashing);
            }
            else if (isPhysicallyGrounded && !hardLandingPlayed && (isHardLanding || cinematicDropSeen || (s != null && s.willHardLand)))
            {
                if (state != "hard_land")
                {
                    cinematicDropSeen = false;
                    SetState("hard_land", false, true);
                }
                else if (elapsed >= clip.Duration)
                {
                    cinematicDropSeen = false;
                    hardLandingPlayed = true;
                    SetState("idle", true);
                }
            }
            else if (isPhysicallyGrounded && state == "hard_land")
            {
                if (!isHardLanding && moving)
                {
                    cinematicDropSeen = false;
                    hardLandingPlayed = true;
                    SetState(!shooting ? "run" : (diagonal && direction.y > 0f ? "run_shoot_diagonal_up" : "run_shoot_forward"), true);
                }
                else if (elapsed >= clip.Duration)
                {
                    cinematicDropSeen = false;
                    hardLandingPlayed = true;
                    SetState("idle", true);
                }
            }
            else if (isNativePowerup)
            {
                if (!powerupPlayed)
                {
                    if (state != "powerup") SetState("powerup", false);
                    else if (elapsed >= clip.Duration)
                    {
                        powerupPlayed = true;
                        SetState("idle", true);
                    }
                }
            }
            else if (state == "powerup")
            {
                if (elapsed >= clip.Duration)
                {
                    powerupPlayed = true;
                    SetState("idle", true);
                }
            }
            else if (isPhysicallyGrounded && firingPose && !s.transitioning)
            {
                if (firePose.Running)
                {
                    SetState(firePose.Clip, true);
                }
                else if (elapsed < clip.Duration)
                {
                    SetState(firePose.Clip, false);
                }
                else if (crouching)
                {
                    if (mod.Shooting) SetState("duck_shooting_hold", true);
                    else SetState("duck_idle", true);
                }
                else
                {
                    if (mod.Shooting) SetState("shoot_" + suffix + "_hold", true);
                    else SetState("idle", true);
                }
            }
            else if (airPose != null)
            {
                SetState(airPose, airPose == "jump_descend" || s.superDashing);
            }
            else if (s.inAcid || s.swimming)
            {
                SetState("idle", true);
            }
            else if (crouching)
            {
                if (shooting)
                {
                    SetState("duck_shooting_hold", true);
                }
                else if (state == "duck_transition_in" && elapsed < clip.Duration) { }
                else if (state != "duck_idle" && state != "duck_transition_in" && state != "duck_shooting_fire" && state != "duck_shooting_hold")
                {
                    SetState("duck_transition_in", false);
                }
                else
                {
                    SetState("duck_idle", true);
                }
            }
            else if (!isPhysicallyGrounded)
            {
                SetState("jump", true);
            }
            else if (isPhysicallyGrounded && moving && (!shooting || (Mathf.Abs(direction.x) > 0.3f && direction.y >= 0f)))
            {
                SetState(!shooting ? "run" : (diagonal && direction.y > 0f ? "run_shoot_diagonal_up" : "run_shoot_forward"), true);
            }
            else if (shooting)
            {
                SetState("shoot_" + suffix + "_hold", true);
            }
            else if (mod.IsAimLocked)
            {
                // Locked 8-direction aim stance
                SetState("locked_" + suffix, true);
            }
            else if (hero.vertical_input > 0.5f)
            {
                SetState("locked_up", true);
            }
            else if (state == "duck_transition_out")
            {
                if (elapsed >= clip.Duration) SetState("idle", true);
            }
            else if (state != null && state.StartsWith("duck", StringComparison.Ordinal) && state != "duck_transition_out")
            {
                SetState("duck_transition_out", false);
            }
            else
            {
                SetState("idle", true);
            }

            PresentFrame(clip.Sample(elapsed));

            UpdateTransformAndVisibility(s, direction);
        }

        private void UpdateTransformAndVisibility(HeroControllerStates s, Vector2 direction)
        {
            Vector3 parent = hero.transform.lossyScale;
            child.transform.localScale = new Vector3(scale / Mathf.Max(Mathf.Abs(parent.x), 0.01f), scale / Mathf.Max(Mathf.Abs(parent.y), 0.01f), 1f);

            if (!anchoredToBody && bodyCollider != null)
            {
                var bounds = bodyCollider.bounds;
                if (bounds.size.y > 0f)
                {
                    var pivot = new Vector3(bounds.center.x, bounds.min.y - feetInSprite * scale + mod.VisualY.Value,
                        child.transform.position.z);
                    baseOffset = hero.transform.InverseTransformPoint(pivot);
                    anchoredToBody = true;
                }
            }

            // Idle and crouch share the source pivot and foot line.
            child.transform.localPosition = state == "death_ghost"
                ? hero.transform.InverseTransformPoint(deathGhostOrigin + Vector3.up *
                    (125f * mod.MotionScale * (Time.time - deathGhostStartedAt)))
                : baseOffset;

            // Facing direction: align with shot direction if shooting or locked, else facingRight
            bool faceRight = !(s.dashing || s.shadowDashing || s.superDashing) &&
                (mod.Shooting || mod.IsAimLocked || emissionFrame == Time.frameCount || Time.time < fireUntil)
                ? MuzzleRules.FacesRight(direction.x, s.facingRight) : s.facingRight;
            FacingRight = parryFrame.Frozen ? parryFrame.FacingRight : faceRight;
            replacement.flipX = ParryArt.RendererFlipX(FacingRight, parent.x < 0f);

            MatchNativeSorting();

            bool visible = dashPose == null || state != dashPose || !dashSmokeSpawned ||
                mod.Charms?.HideDuringSmokeBombDash != true;
            replacement.enabled = visible;
            if (s.dead || s.hazardDeath) healerFlashAt = -1f;
            int flashFrame = healerFlashAt < 0f || Time.time < healerFlashAt || mod.Super?.IsInvincible == true
                ? -1 : (int)((Time.time - healerFlashAt) * 24f);
            replacement.color = flashFrame == 0 || flashFrame == 6 ? new Color(1f, 115f / 255f, 201f / 255f, 1f) :
                flashFrame == 1 || flashFrame == 4 ? new Color(1f, 56f / 255f, 179f / 255f, 1f) : Color.white;
            if (flashFrame >= 8) healerFlashAt = -1f;
            SuppressHostRenderer();
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveOriginVisual(parryFrame.Frozen ? parryPose : state,
                parryFrame.Frozen ? parryFrame.FrozenIndex : clip.SampleIndex(elapsed), replacement);
#endif

            if (lastVisible != visible)
            {
                lastVisible = visible;
                mod.LogVisual("VISIBILITY " + visible);
            }
        }

        private void MatchNativeSorting()
        {
            replacement.sortingLayerID = original.sortingLayerID;
            replacement.sortingOrder = original.sortingOrder;
        }

        internal void SuppressHostRenderer()
        {
            if (original != null) original.forceRenderingOff = true;
        }

        public void Dispose()
        {
            parryFrame.Release();
            if (original != null) original.forceRenderingOff = originalForceRenderingOff;
            if (child != null)
            {
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
    }
}
