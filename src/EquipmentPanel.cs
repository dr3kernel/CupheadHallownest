using System;
using System.IO;
#if !CUPHEAD_STATIC
using BepInEx;
#endif
#if !CUPHEAD_STATIC
using BepInEx.Configuration;
#endif
using InControl;
using UnityEngine;
using Weapon = CupheadHallownest.ModEntry.Weapon;
using SuperType = CupheadHallownest.CupheadSuperSystem.SuperType;

namespace CupheadHallownest
{
    // Equipment is stored outside Hollow Knight's save data, keyed by its active slot.
    internal sealed class EquipmentPanel : MonoBehaviour
    {
        private static readonly string[] WeaponNames =
        {
            "Peashooter", "Spread", "Chaser", "Roundabout", "Lobber", "Charge", "Crackshot", "Converge", "Twist-Up"
        };
        private static readonly string[] WeaponDescriptions =
        {
            "Disparo reto de longo alcance.",
            "Leque de disparos para alvos próximos.",
            "Projéteis que perseguem inimigos.",
            "Disparo bumerangue que inverte a direção.",
            "Projétil que quica e segue em arco.",
            "Segure o tiro para carregar e solte para disparar.",
            "O projétil se parte e lança um fragmento teleguiado.",
            "Três trajetórias que se aproximam com a mira fixa.",
            "Disparos em arco que sobem em direção ao teto."
        };
        private static readonly string[] SuperDescriptions =
        {
            "Dispara um feixe horizontal de energia.",
            "Protege Cuphead temporariamente contra dano.",
            "Invoca um fantasma que causa dano em área."
        };
        private static readonly string[] CharmDescriptions =
        {
            "Nenhum efeito de Charm.",
            "Protege Cuphead durante o Dash.",
            "Recarrega o medidor de Super com o tempo.",
            "Adiciona 1 HP e reduz o dano dos tiros.",
            "Adiciona 2 HP e reduz o dano dos tiros.",
            "Automatiza a primeira tentativa de Parry no ar.",
            "Transforma o Parry em um golpe que causa dano.",
            "Recupera 1 HP no 1º, 3º e 6º Parry bem-sucedido."
        };
        private static readonly Color PanelColor = new Color(.09f, .10f, .13f, .97f);
        private static readonly Color CardColor = new Color(.16f, .17f, .21f, 1f);
        private static readonly Color HoverColor = new Color(.23f, .24f, .29f, 1f);
        private static readonly Color AccentColor = new Color(.96f, .78f, .42f, 1f);

        private ModEntry mod;
        private int slot = -1;
        private CupheadSuperSystem appliedSuper;
        private ConfigFile file;
        private ConfigEntry<Weapon> shotA, shotB;
        private ConfigEntry<SuperType> super;
        private ConfigEntry<CupheadCharm> charm;
        private ConfigEntry<bool> useShotB;
        private bool open, help;
        private bool UsingB => useShotB != null && useShotB.Value;
        internal Weapon WeaponA => shotA != null ? shotA.Value : (mod?.Weapons?.CurrentWeapon ?? Weapon.Peashooter);
        internal Weapon WeaponB => shotB != null ? shotB.Value : Weapon.Spread;
        internal bool IsUsingWeaponB => UsingB;
        private bool releasePending;
        private int closedFrame;
        private HeroActions capturedActions;
        private bool actionsWereEnabled;
        private int focusedCard;
        internal bool CapturesInput => open || releasePending;
        internal bool CapturesMovement => open;
        private float nextStats;
        private string stats;
        private string panelTitle;
        private GUIStyle titleStyle, nameStyle, detailStyle, iconStyle;
        private CardIcon[] superIcons, charmIcons;
        private int changedCard = -1;
        private float changedAt;

        internal void Init(ModEntry owner)
        {
            mod = owner;
            superIcons = ReadIcons("equip_icon_super_", "beam", "invincible", "ghost");
            charmIcons = ReadIcons("equip_icon_charm_", null, "smoke-dash", "coffee",
                "hp1", "hp2", "parry_slapper", "parry_attack", "healer");
        }

        internal void Bind(int activeSlot)
        {
            if (activeSlot < 1 || activeSlot > 4) return;
            if (slot == activeSlot && appliedSuper == mod.Super) return;
            if (slot != activeSlot)
            {
                mod.Charms.ResetOriginalDamage();
                slot = activeSlot;
                panelTitle = "Equipamento · perfil " + slot;
                Close();
                try
                {
#if CUPHEAD_STATIC
                    file = new ConfigFile(ModEntry.Id + ".equip-v1-slot" + slot);
#else
                    file = new ConfigFile(Path.Combine(Paths.ConfigPath, ModEntry.Id + ".equip-v1-slot" + slot + ".cfg"), false);
                    file.SaveOnConfigSet = false;
#endif
                    BindEntries();
                }
                catch (Exception error)
                {
                    file = null;
                    mod.Log("CH_EQUIPMENT_UNAVAILABLE " + error.Message);
                }
            }
            appliedSuper = mod.Super;
            Apply(false);
        }

        private void BindEntries()
        {
            shotA = file.Bind("Equipment", "ShotA", Weapon.Peashooter);
            shotB = file.Bind("Equipment", "ShotB", Weapon.Spread);
            useShotB = file.Bind("Equipment", "UseShotB", false);
            super = file.Bind("Equipment", "Super", SuperType.SuperI_EnergyBeam);
            charm = file.Bind("Equipment", "Charm", CupheadCharm.SmokeBomb);
            if (!mod.Weapons.HasWeapon(shotA.Value)) shotA.Value = Weapon.Peashooter;
            if (!mod.Weapons.HasWeapon(shotB.Value)) shotB.Value = shotA.Value;
            if (!Enum.IsDefined(typeof(SuperType), super.Value)) super.Value = SuperType.SuperI_EnergyBeam;
            if (charm.Value < CupheadCharm.None || charm.Value > CupheadCharm.HeartRing)
                charm.Value = CupheadCharm.SmokeBomb;
        }

        internal void Swap()
        {
            if (file == null) return;
            useShotB.Value = !UsingB;
            mod.Weapons.SelectWeapon(UsingB ? shotB.Value : shotA.Value, true);
            SaveEquipment();
        }

        private void Apply(bool notify)
        {
            if (file == null) return;
            mod.Weapons.SelectWeapon(UsingB ? shotB.Value : shotA.Value, notify);
            mod.Super?.SelectSuper(super.Value);
            mod.Charms.SelectCharm(charm.Value);
        }

        internal void Poll()
        {
            var hero = HeroController.SilentInstance;
            if (mod.Inputs?.IsInputAllowed() != true || hero == null)
            {
                Close();
                return;
            }
            var pad = InputManager.ActiveDevice;
            if (releasePending)
            {
                // Give InControl a full frame to sample the re-enabled actions.
                if (Time.frameCount > closedFrame + 1 && !CardButtonsHeld(pad) &&
                    !CombatKeysHeld() && !NativeActionsActive()) Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F1)) help = !help;
            if (file != null && Input.GetKeyDown(KeyCode.F2))
            {
                if (open) { BeginClose(); return; }
                if (!hero.cState.onGround || hero.cState.dashing || hero.cState.casting ||
                    hero.cState.focusing || hero.cState.recoiling || mod.Super?.IsExecuting == true ||
                    mod.Parry?.IsFrozen == true) return;
                var handler = HollowKnightHostAdapter.ReadInputHandler(hero);
                capturedActions = handler?.inputActions;
                if (capturedActions != null)
                {
                    actionsWereEnabled = capturedActions.Enabled;
                    capturedActions.ClearInputState();
                    capturedActions.Enabled = false;
                }
                mod.Parry?.ResetScene();
                mod.Weapons.Suspend();
                open = true;
                focusedCard = UsingB ? 1 : 0;
                changedCard = -1;
                return;
            }
            if (!open) return;
            if (Input.GetKeyDown(KeyCode.Escape) || pad?.Action2.WasPressed == true) { BeginClose(); return; }
            if (Input.GetKeyDown(KeyCode.UpArrow) || pad?.DPadUp.WasPressed == true || pad?.LeftStickUp.WasPressed == true)
                focusedCard = (focusedCard + 3) % 4;
            else if (Input.GetKeyDown(KeyCode.DownArrow) || pad?.DPadDown.WasPressed == true || pad?.LeftStickDown.WasPressed == true)
                focusedCard = (focusedCard + 1) % 4;
            else if (Input.GetKeyDown(KeyCode.LeftArrow) || pad?.DPadLeft.WasPressed == true || pad?.LeftStickLeft.WasPressed == true)
                ChangeSelection(focusedCard, -1);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Return) ||
                pad?.DPadRight.WasPressed == true || pad?.LeftStickRight.WasPressed == true || pad?.Action1.WasPressed == true)
                ChangeSelection(focusedCard, 1);
        }

        private static bool CardButtonsHeld(InputDevice pad) =>
            Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.Escape) ||
            (pad != null && (pad.Action1.IsPressed || pad.Action2.IsPressed ||
                pad.Action3.IsPressed || pad.Action4.IsPressed));

        private bool CombatKeysHeld()
        {
            var keys = mod.Inputs;
            return Input.GetKey(keys.KeyJump) || Input.GetKey(KeyCode.Space) || Input.GetKey(keys.KeyShoot) ||
                Input.GetKey(keys.KeyDash) || Input.GetKey(keys.KeyEX) || Input.GetKey(keys.KeySuper) ||
                Input.GetKey(keys.EffectiveHealKey) || Input.GetKey(keys.KeySwitchWeapon) || Input.GetKey(keys.KeyLockAim) ||
                Input.GetKey(keys.KeyLockAimAlt) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl);
        }

        private bool NativeActionsActive() =>
            ActionActive(capturedActions?.jump) || ActionActive(capturedActions?.attack) ||
            ActionActive(capturedActions?.dash) || ActionActive(capturedActions?.cast) ||
            ActionActive(capturedActions?.superDash) || ActionActive(capturedActions?.dreamNail);

        private static bool ActionActive(PlayerAction action) =>
            action != null && (action.IsPressed || action.WasReleased);

        private void BeginClose()
        {
            RestoreCapturedActions();
            open = false;
            releasePending = true;
            closedFrame = Time.frameCount;
        }

        internal void Close()
        {
            if (open) RestoreCapturedActions();
            open = releasePending = false;
            capturedActions = null;
        }

        private void RestoreCapturedActions()
        {
            if (capturedActions == null) return;
            capturedActions.ClearInputState();
            capturedActions.Enabled = actionsWereEnabled;
        }

        private void OnDisable() => Close();

        private void OnGUI()
        {
            if (mod == null || !mod.Active || mod.Inputs?.IsInputAllowed() != true) return;
            if (open && file != null) DrawEquipment();
            if (mod.ShowPerformance.Value)
            {
                if (stats == null || Time.unscaledTime >= nextStats)
                {
                    float dt = Mathf.Max(.0001f, Time.unscaledDeltaTime);
                    stats = string.Format("{0:0} FPS · {1:0.0} ms · {2} projéteis", 1f / dt, dt * 1000f, mod.Pool.ActiveCount);
                    nextStats = Time.unscaledTime + .25f;
                }
                GUI.Label(new Rect(Mathf.Max(8, Screen.width - 246), 16, 236, 24), stats);
            }
            if (help)
            {
                var key = mod.Inputs;
                GUI.Box(new Rect(16, Screen.height - 104, Mathf.Min(540f, Screen.width - 32f), 88), "Controles de Cuphead");
                GUI.Label(new Rect(26, Screen.height - 77, Screen.width - 52, 22),
                    "Setas: mira  " + Key(key.KeyJump) + " Salto/Parry  " + Key(key.KeyShoot) + " Tiro  " + Key(key.KeyDash) + " Dash");
                GUI.Label(new Rect(26, Screen.height - 53, Screen.width - 52, 22),
                    Key(key.KeyEX) + " EX  " + Key(key.KeySuper) + " Super  " + Key(key.EffectiveHealKey) + " Cura  " +
                    Key(key.KeyLockAim) + "/Shift Mira fixa  " + Key(key.KeySwitchWeapon) + " Troca");
            }
        }

        private static string Key(KeyCode key) => Input.GetKey(key) ? "[" + key + "]" : key.ToString();

        private void DrawEquipment()
        {
            EnsureStyles();
            float scale = ScaleSystem.HudScale(Screen.width, Screen.height);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            try
            {
                Fill(new Rect(16, 172, 520, 274), PanelColor);
                GUI.Label(new Rect(29, 179, 300, 28), panelTitle, titleStyle);
                GUI.Label(new Rect(29, 416, 485, 24), "↑ ↓ Cartão   ← → Escolha   Enter/A troca   F2/B fecha", detailStyle);

                Weapon a = shotA.Value, b = shotB.Value;
                SuperType selectedSuper = super.Value;
                CupheadCharm selectedCharm = charm.Value;
                if (DrawCard(0, UsingB ? "Shot-A" : "Shot-A · em uso", WeaponNames[(int)a],
                    WeaponDescriptions[(int)a], new CardIcon(mod.UI?.GetWeaponIcon(a)), !UsingB))
                    ChangeSelection(0, 1);
                if (DrawCard(1, UsingB ? "Shot-B · em uso" : "Shot-B", WeaponNames[(int)b],
                    WeaponDescriptions[(int)b], new CardIcon(mod.UI?.GetWeaponIcon(b)), UsingB))
                    ChangeSelection(1, 1);
                if (DrawCard(2, "Super", mod.Super.GetDisplayName(), SuperDescriptions[(int)selectedSuper],
                    superIcons[(int)selectedSuper]))
                    ChangeSelection(2, 1);
                if (DrawCard(3, "Charm", selectedCharm == CupheadCharm.None ? "Sem Charm" : mod.Charms.GetDisplayName(),
                    CharmDescriptions[(int)selectedCharm], charmIcons[(int)selectedCharm],
                    fallback: selectedCharm == CupheadCharm.HeartRing ? "+HP" : "—"))
                    ChangeSelection(3, 1);
            }
            finally { GUI.matrix = previous; }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            detailStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            iconStyle = new GUIStyle(nameStyle) { alignment = TextAnchor.MiddleCenter };
        }

        private bool DrawCard(int index, string label, string name, string description, CardIcon icon,
            bool active = false, string fallback = "—")
        {
            var rect = new Rect(28 + index % 2 * 252, 213 + index / 2 * 102, 244, 94);
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (Event.current.type != EventType.Repaint) return clicked;

            bool hover = rect.Contains(Event.current.mousePosition);
            float flash = index == changedCard ? Mathf.Clamp01(1f - (Time.unscaledTime - changedAt) / .28f) : 0f;
            Color border = active || hover || index == focusedCard ? AccentColor : new Color(.35f, .37f, .42f, 1f);
            Fill(rect, Color.Lerp(border, Color.white, flash));
            Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), hover ? HoverColor : CardColor);
            var iconRect = new Rect(rect.x + 9, rect.y + 25, 46, 46);
            Fill(iconRect, PanelColor);
            if (icon.Texture == null) GUI.Label(iconRect, fallback, iconStyle);
            else icon.Draw(iconRect);
            GUI.Label(new Rect(rect.x + 62, rect.y + 5, 173, 19), label, detailStyle);
            GUI.Label(new Rect(rect.x + 62, rect.y + 24, 173, 23), name, nameStyle);
            GUI.Label(new Rect(rect.x + 62, rect.y + 48, 173, 41), description, detailStyle);
            return clicked;
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private CardIcon[] ReadIcons(string prefix, params string[] keys)
        {
            var icons = new CardIcon[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == null) continue;
                var sprite = mod.Atlas?.TryExact(prefix + keys[i] + "_0001");
                if (sprite == null || sprite.texture == null || sprite.packingRotation != SpritePackingRotation.None)
                    continue;
                var uv = sprite.uv;
                if (uv.Length == 0) continue;
                Vector2 min = uv[0], max = uv[0];
                foreach (var point in uv)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                if (max.x > min.x && max.y > min.y)
                    icons[i] = new CardIcon(sprite.texture, new Rect(min.x, min.y, max.x - min.x, max.y - min.y));
            }
            return icons;
        }

        private readonly struct CardIcon
        {
            internal readonly Texture2D Texture;
            private readonly Rect uv;

            internal CardIcon(Texture2D texture) : this(texture, new Rect(0, 0, 1, 1)) { }

            internal CardIcon(Texture2D texture, Rect uv)
            {
                Texture = texture;
                this.uv = uv;
            }

            internal void Draw(Rect frame)
            {
                float width = uv.width * Texture.width;
                float height = uv.height * Texture.height;
                float scale = (frame.width - 6) / Mathf.Max(width, height);
                width *= scale;
                height *= scale;
                GUI.DrawTextureWithTexCoords(new Rect(frame.x + (frame.width - width) * .5f,
                    frame.y + (frame.height - height) * .5f, width, height), Texture, uv);
            }
        }

        private void ChangeSelection(int card, int direction)
        {
            focusedCard = card;
            switch (card)
            {
                case 0: shotA.Value = NextWeapon(shotA.Value, direction); break;
                case 1: shotB.Value = NextWeapon(shotB.Value, direction); break;
                case 2: super.Value = (SuperType)Cycle((int)super.Value, direction, SuperDescriptions.Length); break;
                case 3: charm.Value = (CupheadCharm)Cycle((int)charm.Value, direction, CharmDescriptions.Length); break;
            }
            SaveAndApply(card);
        }

        private static int Cycle(int value, int direction, int count) => (value + direction + count) % count;

        private Weapon NextWeapon(Weapon current, int direction)
        {
            for (int i = 1; i <= 9; i++)
            {
                var candidate = (Weapon)Cycle((int)current, i * direction, 9);
                if (mod.Weapons.HasWeapon(candidate)) return candidate;
            }
            return current;
        }

        private void SaveAndApply(int index)
        {
            Apply(true);
            changedCard = index;
            changedAt = Time.unscaledTime;
            CupheadAudioSystem.Play("sfx_player_weapon_swap");
            SaveEquipment();
        }

        private void SaveEquipment()
        {
            try { file.Save(); }
            catch (Exception error) { mod.Log("CH_EQUIPMENT_SAVE_FAILED " + error.Message); }
        }
    }
}
