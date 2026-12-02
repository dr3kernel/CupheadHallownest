using System;
#if !CUPHEAD_STATIC
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Pure keyboard and gamepad input manager for CupheadHallownest.
    /// Strictly adheres to authentic Cuphead 8-way directional aiming,
    /// completely eliminating any mouse aiming, clicks, or scrollwheel.
    /// </summary>
    internal sealed class CupheadInputController
    {
        private readonly ModEntry mod;
        private readonly HeroController hero;
        private InputHandler handler;
        private bool checkingHeal;
        private bool facingRight, lastNativeFacingRight, hasAimFacing;
        private int lastAimDiagMask = -1;
        private int aimDiagRemaining = 512;
#if CUPHEAD_STATIC
        private static bool TryReadWinKeys(out int mask)
        {
            mask = 0;
            return false;
        }
#else
        private static bool winKeyProbeFailed;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static bool TryReadWinKeys(out int mask)
        {
            mask = 0;
            if (winKeyProbeFailed) return false;
            try
            {
                if ((GetAsyncKeyState(0xA0) & 0x8000) != 0) mask |= 1 << 0; // VK_LSHIFT
                if ((GetAsyncKeyState(0xA1) & 0x8000) != 0) mask |= 1 << 1; // VK_RSHIFT
                if ((GetAsyncKeyState(0x58) & 0x8000) != 0) mask |= 1 << 2; // VK_X
                if ((GetAsyncKeyState(0x26) & 0x8000) != 0) mask |= 1 << 3; // VK_UP
                if ((GetAsyncKeyState(0x25) & 0x8000) != 0) mask |= 1 << 4; // VK_LEFT
                if ((GetAsyncKeyState(0x27) & 0x8000) != 0) mask |= 1 << 5; // VK_RIGHT
                if ((GetAsyncKeyState(0xA2) & 0x8000) != 0) mask |= 1 << 6; // VK_LCONTROL
                return true;
            }
            catch
            {
                winKeyProbeFailed = true;
                return false;
            }
        }
#endif

        internal readonly struct Aim
        {
            internal readonly Vector2 Direction;
            internal readonly bool FacingRight, Crouching, Grounded, Locked;

            internal Aim(Vector2 direction, bool facingRight, bool crouching, bool grounded, bool locked)
            {
                Direction = direction;
                FacingRight = facingRight;
                Crouching = crouching;
                Grounded = grounded;
                Locked = locked;
            }

            internal bool Matches(Aim other) => Direction.x == other.Direction.x && Direction.y == other.Direction.y &&
                FacingRight == other.FacingRight && Crouching == other.Crouching &&
                Grounded == other.Grounded && Locked == other.Locked;

            internal MuzzleRules.Pose EmissionPose(bool moving) =>
                MuzzleRules.Resolve(Direction.x, Direction.y, Grounded, moving, Crouching, Locked);
        }

        // Configurable Keybindings (Default classic layout)
        public KeyCode KeyJump = KeyCode.Z;
        public KeyCode KeyShoot = KeyCode.X;
        public KeyCode KeyDash = KeyCode.C;
        public KeyCode KeyEX = KeyCode.V;
        public KeyCode KeySuper = KeyCode.B;
        public KeyCode KeyHeal = KeyCode.A;
        public KeyCode KeyLockAim = KeyCode.LeftShift;
        public KeyCode KeyLockAimAlt = KeyCode.RightShift;
        public KeyCode KeySwitchWeapon = KeyCode.Tab;

        internal KeyCode EffectiveHealKey =>
            mod?.UseAlternativeWASD?.Value == true && KeyHeal == KeyCode.A ? KeyCode.H : KeyHeal;

        private bool IsAltShootHeld =>
            mod?.ShootAltKey != null && mod.ShootAltKey.Value != KeyCode.None && Input.GetKey(mod.ShootAltKey.Value);
        private bool IsAltShootDown =>
            mod?.ShootAltKey != null && mod.ShootAltKey.Value != KeyCode.None && Input.GetKeyDown(mod.ShootAltKey.Value);
        private bool IsNumPadUpLeftHeld =>
            mod?.EnableNumPadUpLeft?.Value == true && Input.GetKey(KeyCode.Keypad7);

        internal bool IsAimLocked { get; private set; }
        private bool aimLockToggled;

        internal void ResetAimLock()
        {
            aimLockToggled = false;
            IsAimLocked = false;
        }

        private bool GamepadModifierHeld => mod.CupheadGamepadModifier.Value != KeyCode.None &&
                                            Input.GetKey(mod.CupheadGamepadModifier.Value);

        internal CupheadInputController(ModEntry m, HeroController h)
        {
            mod = m;
            hero = h;
            handler = HollowKnightHostAdapter.ReadInputHandler(h);
        }

        internal bool TryApplyKeyboardLayout(string value)
        {
            var entries = (value ?? "").Split(',');
            if (entries.Length != 8) return false;
            var keys = new KeyCode[entries.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                if (!Enum.TryParse(entries[i].Trim(), true, out keys[i]) ||
                    !Enum.IsDefined(typeof(KeyCode), keys[i]) || keys[i] == KeyCode.None ||
                    keys[i] == KeyCode.UpArrow || keys[i] == KeyCode.DownArrow ||
                    keys[i] == KeyCode.LeftArrow || keys[i] == KeyCode.RightArrow ||
                    keys[i].ToString() == "F1" || keys[i].ToString() == "F2") return false;
                for (int j = 0; j < i; j++) if (keys[j] == keys[i]) return false;
            }
            KeyJump = keys[0]; KeyShoot = keys[1]; KeyDash = keys[2]; KeyEX = keys[3];
            KeySuper = keys[4]; KeyHeal = keys[5]; KeyLockAim = keys[6]; KeySwitchWeapon = keys[7];
            return true;
        }

        internal bool IsInputAllowed()
        {
            if (hero == null || hero.cState == null) return false;
            var game = GameManager.instance;
            if (game == null || game.isPaused || game.IsInSceneTransition || game.IsLoadingSceneTransition) return false;

            var s = hero.cState;
            if (s.dead || s.hazardDeath || s.hazardRespawning || s.transitioning ||
                hero.transitionState == GlobalEnums.HeroTransitionState.ENTERING_SCENE ||
                hero.transitionState == GlobalEnums.HeroTransitionState.DROPPING_DOWN ||
                hero.playerData?.atBench == true) return false;
            if (!hero.acceptingInput || hero.controlReqlinquished ||
                hero.hero_state == GlobalEnums.ActorStates.no_input) return false;

            return true;
        }

        internal ParryInput ReadParryInput()
        {
            if (mod.EquipmentCapturesInput) return ParryInput.None;
            if (handler == null) handler = HollowKnightHostAdapter.ReadInputHandler(hero);
            var actions = handler != null ? handler.inputActions : null;
            ParryInput pressed = ParryInput.None;
            if (Input.GetKeyDown(KeyJump) || Input.GetKeyDown(KeyCode.Space) || actions?.jump?.WasPressed == true)
                pressed |= ParryInput.Jump;
            if (Input.GetKeyDown(KeyShoot) || IsAltShootDown || actions?.attack?.WasPressed == true)
                pressed |= ParryInput.Shoot;
            if (Input.GetKeyDown(KeyDash) || actions?.dash?.WasPressed == true)
                pressed |= ParryInput.Dash;
            return pressed;
        }

        internal void PollInput()
        {
            if (mod.EquipmentCapturesInput)
            {
                ResetAimLock();
                mod.Weapons.Suspend();
                return;
            }
            if (mod.Parry?.IsFrozen == true || mod.Parry?.NativeReplayPending == true) return;
            if (!IsInputAllowed())
            {
                ResetAimLock();
                mod.Weapons.HandleAttackInput(hero, false);
                return;
            }

            // 1. Lock Aim Stance (Configured key, Left/Right Shift, Left Ctrl or Gamepad Left Trigger)
            bool lockAimKeyboard;
            if (mod.AimLockToggle?.Value == true)
            {
                if (Input.GetKeyDown(KeyLockAim) || Input.GetKeyDown(KeyLockAimAlt) ||
                    Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.LeftControl))
                    aimLockToggled = !aimLockToggled;
                lockAimKeyboard = aimLockToggled;
            }
            else
            {
                aimLockToggled = false;
                lockAimKeyboard = Input.GetKey(KeyLockAim) || Input.GetKey(KeyLockAimAlt) ||
                                  Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl);
            }
            bool lockAimGamepad = false;
            bool shootGamepad = false;
            bool specialDownGamepad = false;
            bool switchWeaponGamepad = false;

            if (handler == null) handler = HollowKnightHostAdapter.ReadInputHandler(hero);
            var actions = handler != null ? handler.inputActions : null;
            bool modifier = GamepadModifierHeld;
            var player = hero.playerData;
            if (actions != null)
            {
                lockAimGamepad = actions.superDash != null && actions.superDash.IsPressed &&
                                 (modifier || player == null || !player.hasSuperDash);
                shootGamepad = actions.attack != null && (actions.attack.IsPressed || actions.attack.WasPressed);

                // Keep the native actions for the abilities once the respective upgrades are acquired.
                specialDownGamepad = actions.cast != null && actions.cast.WasPressed &&
                                     (modifier || player == null || !player.hasSpell);
                switchWeaponGamepad = actions.dreamNail != null && actions.dreamNail.WasPressed &&
                                      (modifier || player == null || !player.hasDreamNail);
            }

            IsAimLocked = lockAimKeyboard || lockAimGamepad;

            // 2. Continuous Shooting (X key, optional ShootAltKey, or Gamepad Attack button)
            bool shootKeyboard = Input.GetKey(KeyShoot) || IsAltShootHeld;
            bool shootActive = shootKeyboard || shootGamepad;

            bool bufferedShot = mod.Parry?.TakeBufferedInput(ParryInput.Shoot) == true;
            Aim aim = ReadAim();
            mod.Weapons.HandleAttackInput(hero, shootActive || bufferedShot, aim);

            if (Input.GetKeyDown(EffectiveHealKey)) TryHeal();

            if (Input.GetKeyDown(KeySuper))
            {
                mod.Super?.TriggerSuper();
            }
            else if (Input.GetKeyDown(KeyEX))
            {
                mod.Weapons.TriggerEXShot(hero, aim);
            }
            else if (specialDownGamepad && !Input.GetKeyDown(EffectiveHealKey) && mod.Super != null)
            {
                if (mod.Super.CanUseSuper()) mod.Super.TriggerSuper();
                else mod.Weapons.TriggerEXShot(hero, aim);
            }

            // 4. Switch Weapon (Tab key or Gamepad Dream Nail button)
            bool switchWeaponKeyboard = Input.GetKeyDown(KeySwitchWeapon);

            if (switchWeaponKeyboard || switchWeaponGamepad)
            {
                mod.SwapEquippedWeapon();
            }
        }

        private void TryHeal()
        {
            var player = hero.playerData;
            if (player == null || player.atBench || player.equippedCharm_27 ||
                player.health >= player.CurrentMaxHealth || hero.cState.casting || hero.cState.focusing) return;
            int cost = player.GetInt("focusMP_amount");
            if (cost <= 0 || player.MPCharge < cost) return;

            checkingHeal = true;
            try
            {
                if (!hero.CanFocus()) return;
            }
            finally { checkingHeal = false; }

            hero.TakeMP(cost);
            hero.AddHealth(1);
        }

        internal bool UsesCupheadChord(string nativeAction)
        {
            if (!IsInputAllowed()) return false;
            if (nativeAction == "CanCast" || nativeAction == "CanFocus")
            {
                if (checkingHeal && nativeAction == "CanFocus") return false;
                if (Input.GetKey(EffectiveHealKey) || Input.GetKey(KeyEX) || Input.GetKey(KeySuper)) return true;
            }
            if (!GamepadModifierHeld || handler == null) return false;
            var actions = handler.inputActions;
            if (actions == null) return false;

            switch (nativeAction)
            {
                case "CanCast":
                case "CanFocus": return actions.cast != null && actions.cast.IsPressed;
                case "CanDreamNail":
                case "CanDreamGate": return actions.dreamNail != null && actions.dreamNail.IsPressed;
                case "CanSuperDash": return actions.superDash != null && actions.superDash.IsPressed;
                default: return false;
            }
        }

        internal Aim ReadAim()
        {
            if (hero == null || hero.cState == null)
                return new Aim(Vector2.right, true, false, false, false);

            var state = hero.cState;
            bool allowed = IsInputAllowed() && !mod.EquipmentCapturesInput;
            if (!hasAimFacing || state.facingRight != lastNativeFacingRight)
                facingRight = state.facingRight;
            hasAimFacing = true;
            lastNativeFacingRight = state.facingRight;

            bool locked = allowed && IsAimLocked;
            bool groundUnlocked = state.onGround && !locked;
            var direction = allowed ? ReadDirectionalInput() : Vector2.zero;
            MuzzleRules.AimAxes(direction.x, direction.y, groundUnlocked, out int x, out int y);
            if (x != 0) facingRight = x > 0;

            bool crouching = groundUnlocked && y < 0 &&
                (!state.inWalkZone || Mathf.Abs(hero.move_input) <= .05f);
            if (groundUnlocked && y < 0) y = 0;
            if (x == 0 && y == 0) x = facingRight ? 1 : -1;
            var resolved = new Aim(new Vector2(x, y).normalized, facingRight, crouching, state.onGround, locked);
            if (mod.EnableDiagnostics.Value && aimDiagRemaining > 0)
            {
                bool kLS = Input.GetKey(KeyCode.LeftShift), kRS = Input.GetKey(KeyCode.RightShift), kLC = Input.GetKey(KeyCode.LeftControl);
                bool kZ = Input.GetKey(KeyJump), kX = Input.GetKey(KeyShoot), kXS = IsAltShootHeld, kNP7 = IsNumPadUpLeftHeld;
                bool kU = Input.GetKey(KeyCode.UpArrow), kL = Input.GetKey(KeyCode.LeftArrow);
                bool kD = Input.GetKey(KeyCode.DownArrow), kR = Input.GetKey(KeyCode.RightArrow);
                var actions = handler?.inputActions;
                bool icJ = actions?.jump?.IsPressed == true, icA = actions?.attack?.IsPressed == true;
                bool icU = actions?.up?.IsPressed == true, icL = actions?.left?.IsPressed == true;
                bool icD = actions?.down?.IsPressed == true, icR = actions?.right?.IsPressed == true;
                bool hasWin = TryReadWinKeys(out int winMask);
                int mask = (kLS ? 1 << 0 : 0) | (kRS ? 1 << 1 : 0) | (kLC ? 1 << 2 : 0) |
                           (kZ ? 1 << 3 : 0) | (kX ? 1 << 4 : 0) | (kU ? 1 << 5 : 0) |
                           (kL ? 1 << 6 : 0) | (kD ? 1 << 7 : 0) | (kR ? 1 << 8 : 0) |
                           (icJ ? 1 << 9 : 0) | (icA ? 1 << 10 : 0) | (icU ? 1 << 11 : 0) |
                           (icL ? 1 << 12 : 0) | (icD ? 1 << 13 : 0) | (icR ? 1 << 14 : 0) |
                           (locked ? 1 << 15 : 0) | (winMask << 16) |
                           (kXS ? 1 << 23 : 0) | (kNP7 ? 1 << 24 : 0);
                if (mask != lastAimDiagMask)
                {
                    lastAimDiagMask = mask;
                    if (mask != 0)
                    {
                        aimDiagRemaining--;
                        string winStr = hasWin
                            ? $"win(LS={((winMask >> 0) & 1)},RS={((winMask >> 1) & 1)},LC={((winMask >> 6) & 1)},X={((winMask >> 2) & 1)},U={((winMask >> 3) & 1)},L={((winMask >> 4) & 1)},R={((winMask >> 5) & 1)})"
                            : "win=UNAVAILABLE";
                        mod.Log(FormattableString.Invariant(
                            $"AIM_DIAG frame={Time.frameCount} keys(LS={(kLS ? 1 : 0)},RS={(kRS ? 1 : 0)},LC={(kLC ? 1 : 0)},Z={(kZ ? 1 : 0)},X={(kX ? 1 : 0)},XS={(kXS ? 1 : 0)},NP7={(kNP7 ? 1 : 0)},U={(kU ? 1 : 0)},L={(kL ? 1 : 0)},D={(kD ? 1 : 0)},R={(kR ? 1 : 0)}) ic(J={(icJ ? 1 : 0)},A={(icA ? 1 : 0)},U={(icU ? 1 : 0)},L={(icL ? 1 : 0)},D={(icD ? 1 : 0)},R={(icR ? 1 : 0)}) {winStr} raw=({direction.x:F2},{direction.y:F2}) resolved=({resolved.Direction.x:F2},{resolved.Direction.y:F2}) grounded={state.onGround} locked={locked} toggle={(mod.AimLockToggle?.Value == true ? 1 : 0)} facingRight={resolved.FacingRight} crouch={resolved.Crouching}"));
                    }
                }
            }
            return resolved;
        }

        internal Vector2 ReadDirectionalInput()
        {
            bool left = Input.GetKey(KeyCode.LeftArrow), right = Input.GetKey(KeyCode.RightArrow);
            bool down = Input.GetKey(KeyCode.DownArrow), up = Input.GetKey(KeyCode.UpArrow);
            if (IsNumPadUpLeftHeld)
            {
                left = true;
                up = true;
            }
            if (mod.UseAlternativeWASD?.Value == true)
            {
                left |= Input.GetKey(KeyCode.A);
                right |= Input.GetKey(KeyCode.D);
                down |= Input.GetKey(KeyCode.S);
                up |= Input.GetKey(KeyCode.W);
            }
            bool keyboard = left || right || down || up;
            var arrows = new Vector2((right ? 1 : 0) - (left ? 1 : 0), (up ? 1 : 0) - (down ? 1 : 0));
            bool partialShot = arrows.sqrMagnitude == 1f && !(left && right) && !(up && down) &&
                (Input.GetKey(KeyShoot) || IsAltShootHeld || Input.GetKey(KeyEX) || Input.GetKeyDown(KeyEX) ||
                 Input.GetKey(KeyJump) || Input.GetKey(KeyCode.Space) || IsAimLocked);
            if (keyboard && !partialShot) return arrows;

            if (handler == null) handler = HollowKnightHostAdapter.ReadInputHandler(hero);
            var actions = handler?.inputActions;
            var sampled = new Vector2(hero.move_input, hero.vertical_input);
            var native = actions?.moveVector?.Vector ?? sampled;
            if (!partialShot) return native;

            // The individual native actions can still contain both axes when the combined vector drops one.
            var digital = new Vector2(
                (actions?.right?.IsPressed == true ? 1 : 0) - (actions?.left?.IsPressed == true ? 1 : 0),
                (actions?.up?.IsPressed == true ? 1 : 0) - (actions?.down?.IsPressed == true ? 1 : 0));
            if (IsMatchingDiagonal(digital, arrows)) return digital;
            MuzzleRules.AimAxes(native.x, native.y, false, out int x, out int y);
            var combined = new Vector2(x, y);
            if (IsMatchingDiagonal(combined, arrows)) return combined;

            // Only recover an axis that another input sample actually reported.
            var host = new Vector2(Mathf.Abs(sampled.x) > .25f ? Mathf.Sign(sampled.x) : 0f,
                Mathf.Abs(sampled.y) > .25f ? Mathf.Sign(sampled.y) : 0f);
            return IsMatchingDiagonal(host, arrows) && (x == 0 || x == host.x) && (y == 0 || y == host.y)
                ? host : arrows;
        }

        private static bool IsMatchingDiagonal(Vector2 candidate, Vector2 arrow) =>
            candidate.x != 0f && candidate.y != 0f &&
            (arrow.x == 0f || arrow.x == candidate.x) && (arrow.y == 0f || arrow.y == candidate.y);
    }
}
