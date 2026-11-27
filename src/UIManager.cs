using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Authentic Cuphead HUD Manager.
    /// Directly renders original extracted Studio MDHR sprites:
    /// - 24 FPS card flip animation sequence (hud_ch_card_flip_0001 to 0006)
    /// - Original HP badges (hud_hp_1 to 9, hud_hp_dead, hud_hp_1_flash) with 2.0x -> 1.0x scale bounce
    /// - Original weapon equip icons (equip_icon_weapon_*)
    /// </summary>
    internal sealed class UIManager : MonoBehaviour
    {
        private static UIManager instance;
        private ModEntry mod;
        private GUIStyle notificationStyle;
        private string notificationText = "";
        private float notificationExpiry = 0f;

        // Original extracted textures
        private Texture2D[] cardFrames; // 0 to 5 -> hud_ch_card_flip_0001 to 0006
        private Texture2D[] hpTextures; // 0 (dead) to 9
        private Texture2D hpFlash1;
        private Texture2D hpFlash2;
        private readonly Dictionary<string, Texture2D> weaponIcons = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        // Spin animation cycle (anim_hud_card_cuphead_spin_a at 24 FPS)
        // Order: 0001 -> 0002 -> 0003 -> 0004 -> 0005 -> 0006 -> 0005 -> 0004 -> 0003 -> 0002
        private static readonly int[] SpinCycle = new int[] { 0, 1, 2, 3, 4, 5, 4, 3, 2, 1 };
        private readonly float[] displayedFills = new float[SuperMeter.CardCount];

        private int lastHealth = 3;
        private float healthChangeTime = -100f;
        private string requestedAssetDirectory;
        private string requestedAssetRoot;
        private bool loadAttempted;
        private string capacityLabel;
        private int lastCapacity;
        private GUIStyle statusStyle;
        private string cardsLabel;
        private int lastCards = -1;
        private int lastCardProgress = -1;
        private string soulLabel;
        private (int Charge, int Capacity, int Reserve, int ReserveCapacity, bool Limited) lastSoul;
        private bool hasCardFrames;

        // Unity keeps the native enabled flags. This component owns only the additional rendering veto.
        private GameCameras cachedCameras;
        private Transform cachedHealthRoot;
        private readonly List<Renderer> healthRenderers = new List<Renderer>(24);
        private readonly List<Renderer> discoveredRenderers = new List<Renderer>(24);
        private float nextHudCheck;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;
        }

        private void OnDisable() => ResetNativeHud();

        private void OnDestroy()
        {
            ReleaseAssets();
            if (instance == this) instance = null;
        }

        private void LateUpdate()
        {
            var hero = HeroController.SilentInstance;
            if (!CanDraw(hero))
            {
                RestoreNativeHud();
                return;
            }

            EnsureAssets();
            if (!mod.SuppressNativeHUD.Value || !CanShowHealth(hero))
            {
                RestoreNativeHud();
                return;
            }
            RefreshNativeHud();
        }

        private bool CanDraw(HeroController hero)
        {
            if (mod == null || !mod.Active || !mod.EnableHUD.Value || !mod.Meter.IsBound ||
                GameManager.instance == null || GameManager.instance.isPaused ||
                GameManager.instance.IsInSceneTransition || GameManager.instance.IsLoadingSceneTransition ||
                !ModEntry.Applies(hero)) return false;
            var state = hero.cState;
            return state != null && !state.dead && !state.transitioning && !state.hazardDeath &&
                   !state.hazardRespawning && hero.transitionState != GlobalEnums.HeroTransitionState.DROPPING_DOWN &&
                   hero.transitionState != GlobalEnums.HeroTransitionState.ENTERING_SCENE;
        }

        private bool CanShowHealth(HeroController hero)
        {
            var data = hero.playerData;
            return data != null && data.maxHealth > 0 && data.maxHealth <= 9 &&
                   data.health > 0 && data.health <= data.maxHealth && data.healthBlue == 0 &&
                   !data.equippedCharm_27 && !data.equippedCharm_29 && !BossSequenceController.BoundShell &&
                   hpTextures != null && hpTextures[data.health] != null;
        }

        private void RefreshNativeHud()
        {
            var cameras = GameCameras.instance;
            if (cameras != cachedCameras)
            {
                ResetNativeHud();
                cachedCameras = cameras;
            }
            if (cameras == null || Time.unscaledTime < nextHudCheck) return;
            nextHudCheck = Time.unscaledTime + 0.5f;

            var root = cameras.hudCanvas != null ? cameras.hudCanvas.transform.Find("Health") : null;
            if (root == null && cameras.soulOrbFSM != null)
                root = cameras.soulOrbFSM.transform.parent?.Find("Health");
            if (root != cachedHealthRoot)
            {
                RestoreNativeHud();
                cachedHealthRoot = root;
            }
            if (root == null) return;

            root.GetComponentsInChildren(true, discoveredRenderers);
            for (int i = healthRenderers.Count - 1; i >= 0; i--)
            {
                var renderer = healthRenderers[i];
                if (renderer != null && discoveredRenderers.Contains(renderer)) continue;
                if (renderer != null) renderer.forceRenderingOff = false;
                healthRenderers.RemoveAt(i);
            }
            foreach (var renderer in discoveredRenderers)
            {
                if (renderer == null || renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                if (!healthRenderers.Contains(renderer)) healthRenderers.Add(renderer);
            }
            discoveredRenderers.Clear();
        }

        private void RestoreNativeHud()
        {
            if (healthRenderers.Count > 0) nextHudCheck = 0f;
            foreach (var renderer in healthRenderers)
                if (renderer != null) renderer.forceRenderingOff = false;
            healthRenderers.Clear();
        }

        internal void ResetNativeHud()
        {
            RestoreNativeHud();
            cachedCameras = null;
            cachedHealthRoot = null;
            nextHudCheck = 0f;
            discoveredRenderers.Clear();
        }

        internal void Init(ModEntry m) { mod = m; }

        private void EnsureAssets()
        {
            string setting = mod.HudAssetDirectory.Value ?? "";
            string root = mod.AssetRoot;
            if (loadAttempted && string.Equals(setting, requestedAssetDirectory, StringComparison.Ordinal) &&
                string.Equals(root, requestedAssetRoot, StringComparison.Ordinal)) return;

            ReleaseAssets();
            requestedAssetDirectory = setting;
            requestedAssetRoot = root;
            loadAttempted = true;
            try
            {
                string directory = setting.Trim();
                if (directory.Length == 0) directory = "hud";
                if (!Path.IsPathRooted(directory)) directory = Path.Combine(root, directory);
                if (!Directory.Exists(directory))
                {
                    mod.Log("CH_HUD_WARNING: original HUD directory not found. Native indicators remain available.");
                    return;
                }
                LoadOriginalHUDTextures(directory);
            }
            catch (Exception error)
            {
                mod.Log("CH_HUD_WARNING: could not load original HUD textures: " + error.Message);
                ClearTextures();
            }
        }

        private void LoadOriginalHUDTextures(string hudDir)
        {
            // 1. Load Card Flip frames (0001 to 0006)
            cardFrames = new Texture2D[6];
            hasCardFrames = true;
            for (int i = 0; i < cardFrames.Length; i++)
            {
                string path = Path.Combine(hudDir, $"hud_ch_card_flip_{i + 1:D4}.png");
                cardFrames[i] = LoadTexture(path);
                hasCardFrames &= cardFrames[i] != null;
            }

            // 2. Load HP badges (0 to 9)
            hpTextures = new Texture2D[10];
            hpTextures[0] = LoadTexture(Path.Combine(hudDir, "hud_hp_dead.png"));
            for (int i = 1; i <= 9; i++)
            {
                string path = Path.Combine(hudDir, $"hud_hp_{i}.png");
                hpTextures[i] = LoadTexture(path);
            }
            hpFlash1 = LoadTexture(Path.Combine(hudDir, "hud_hp_1_flash_0001.png"));
            hpFlash2 = LoadTexture(Path.Combine(hudDir, "hud_hp_1_flash_0002.png"));

            // 3. Load Weapon Icons
            string[] weaponKeys = new string[]
            {
                "peashot", "spread", "homing", "bouncer", "charge",
                "boomerang", "crackshot", "wide_shot", "upshot"
            };

            foreach (var key in weaponKeys)
            {
                string path = Path.Combine(hudDir, $"equip_icon_weapon_{key}_0001.png");
                Texture2D tex = LoadTexture(path);
                if (tex != null) weaponIcons[key] = tex;
            }

            mod.Log("CH_HUD_ASSETS_READ");
        }

        internal void ReleaseAssets()
        {
            ResetNativeHud();
            ClearTextures();
            loadAttempted = false;
        }

        private void ClearTextures()
        {
            if (cardFrames != null)
                foreach (var texture in cardFrames) DestroyTexture(texture);
            if (hpTextures != null)
                foreach (var texture in hpTextures) DestroyTexture(texture);
            DestroyTexture(hpFlash1);
            DestroyTexture(hpFlash2);
            foreach (var texture in weaponIcons.Values) DestroyTexture(texture);
            hasCardFrames = false;
            cardFrames = hpTextures = null;
            hpFlash1 = hpFlash2 = null;
            weaponIcons.Clear();
            Array.Clear(displayedFills, 0, displayedFills.Length);
        }

        private static void DestroyTexture(Texture2D texture)
        {
            if (texture != null) UnityEngine.Object.Destroy(texture);
        }

        private static Texture2D LoadTexture(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            try
            {
                if (ImageConversion.LoadImage(tex, bytes, true)) return tex;
            }
            catch
            {
                DestroyTexture(tex);
                throw;
            }
            DestroyTexture(tex);
            return null;
        }

        internal void ShowNotification(string text, float duration = 2.0f)
        {
            notificationText = text;
            notificationExpiry = Time.time + duration;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var hero = HeroController.SilentInstance;
            if (!CanDraw(hero))
            {
                RestoreNativeHud();
                return;
            }
            EnsureAssets();
            bool showHealth = CanShowHealth(hero);
            if (!showHealth || !mod.SuppressNativeHUD.Value) RestoreNativeHud();

            TrackHealth(hero);

            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;

            try
            {
                // Set reference virtual resolution to 1280x720 (Cuphead native canvas reference resolution)
                float uiScale = Screen.height / 720f;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));

                if (showHealth) DrawOriginalHP(hero);
                DrawOriginalCards(mod.Meter);
                DrawOriginalWeaponIcon();
                if (mod.ShowSoulStatus?.Value == true) DrawSoulStatus(hero);

                if (Time.time < notificationExpiry && !string.IsNullOrEmpty(notificationText))
                    DrawNotification(uiScale);
            }
            finally
            {
                GUI.color = previousColor;
                GUI.matrix = previousMatrix;
            }
        }

        private void TrackHealth(HeroController hero)
        {
            if (hero.playerData == null) return;
            int currentHealth = hero.playerData.health;
            if (currentHealth != lastHealth)
            {
                lastHealth = currentHealth;
                healthChangeTime = Time.time;
            }
        }

        private void DrawOriginalCards(SuperMeter meter)
        {
            if (!hasCardFrames)
            {
                int cards = meter.Cards;
                int progress = (int)(meter.CardFill(cards) * 100f);
                if (lastCards != cards || lastCardProgress != progress)
                {
                    lastCards = cards;
                    lastCardProgress = progress;
                    cardsLabel = "Super " + cards + "/" + SuperMeter.CardCount;
                    if (progress > 0) cardsLabel += "  +" + progress + "%";
                }
                GUI.Label(new Rect(152f, 674f, 175f, 30f), cardsLabel, StatusStyle());
                return;
            }

            const float cardW = 20f;
            const float cardH = 30f;
            const float spacing = 18f; // LevelHUDPlayerSuper.cs: private const float SPACE = 18f;

            // Positioned at bottom-left next to HP badge in 720p virtual space
            float startX = 152f;
            float baseY = 720f - 46f;

            bool superReady = meter.Cards >= SuperMeter.CardCount;
            Color savedColor = GUI.color;

            try
            {
                for (int i = 0; i < SuperMeter.CardCount; i++)
                {
                    float targetFill = meter.CardFill(i);
                    float dt = Time.deltaTime > 0f ? Time.deltaTime : 0.02f;
                    displayedFills[i] = Mathf.Lerp(displayedFills[i], targetFill, dt * 10f);
                    if (Mathf.Abs(displayedFills[i] - targetFill) < 0.005f) displayedFills[i] = targetFill;
                    float fill = displayedFills[i];
                    float x = startX + i * spacing;

                    // Slot background: dim card back frame (hud_ch_card_flip_0006)
                    if (cardFrames[5] != null)
                    {
                        GUI.color = new Color(0.25f, 0.22f, 0.20f, 0.50f);
                        GUI.DrawTexture(new Rect(x, baseY, cardW, cardH), cardFrames[5]);
                    }

                    if (fill <= 0f) continue;

                    if (fill < 1f)
                    {
                        // Vertical slide-in during charge (LevelHUDPlayerSuperCard Y_DIFF = -30f)
                        float slideY = baseY + (1f - fill) * 30f;
                        float visibleH = cardH * fill;

                        GUI.color = Color.white;
                        GUI.DrawTextureWithTexCoords(
                            new Rect(x, slideY + (cardH - visibleH), cardW, visibleH),
                            cardFrames[0], // hud_ch_card_flip_0001 (Face)
                            new Rect(0f, 0f, 1f, fill)
                        );
                    }
                    else
                    {
                        // Card is READY: Authentic 24 FPS Cuphead card spin sequence (anim_hud_card_cuphead_spin_a)
                        int frameIndex = (int)((Time.time * 24f + i * 2.5f) % SpinCycle.Length);
                        int spriteId = SpinCycle[frameIndex];
                        Texture2D spinTex = cardFrames[spriteId];

                        if (superReady)
                        {
                            float pulse = Mathf.PingPong(Time.unscaledTime * 4f, 1f);
                            GUI.color = Color.Lerp(Color.white, new Color(1f, 0.88f, 0.30f, 1f), pulse);
                        }
                        else
                        {
                            GUI.color = Color.white;
                        }

                        if (spinTex != null)
                        {
                            // Maintain original sprite width centered in the card slot
                            float curW = spinTex.width * (cardH / (float)spinTex.height);
                            float curX = x + (cardW - curW) * 0.5f;
                            GUI.DrawTexture(new Rect(curX, baseY, curW, cardH), spinTex);
                        }
                    }
                }
            }
            finally
            {
                GUI.color = savedColor;
            }
        }

        private void DrawOriginalHP(HeroController hero)
        {
            if (hpTextures == null || hero.playerData == null) return;

            int hp = Mathf.Clamp(hero.playerData.health, 0, 9);
            Texture2D hpTex = hpTextures[hp];

            // Flashing animation when HP is 1 (anim_hud_health_1 at 12 FPS)
            if (hp == 1 && hpFlash1 != null && hpFlash2 != null)
            {
                bool flash = ((int)(Time.time * 12f) % 2) == 0;
                hpTex = flash ? hpFlash1 : hpFlash2;
            }

            if (hpTex == null) return;

            float x = 28f;
            float y = 720f - 48f;
            float w = hpTex.width;
            float h = hpTex.height;

            Matrix4x4 savedHpMatrix = GUI.matrix;
            Color savedHpColor = GUI.color;

            try
            {
                // Elastic bounce on health change (LevelHUDPlayerHealth 2.0x -> 1.0x with easeOutSine over 0.30s)
                float elapsed = Time.time - healthChangeTime;
                float scale = 1.0f;
                if (elapsed >= 0f && elapsed < 0.30f)
                {
                    float t = elapsed / 0.30f;
                    float ease = Mathf.Sin(t * (Mathf.PI * 0.5f));
                    scale = Mathf.Lerp(2.0f, 1.0f, ease);
                }

                if (scale != 1.0f)
                {
                    Vector2 pivot = new Vector2(x + w * 0.5f, y + h * 0.5f);
                    GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
                }

                GUI.color = elapsed < 0.15f ? Color.white : new Color(0.95f, 0.95f, 0.95f, 1.0f);
                GUI.DrawTexture(new Rect(x, y, w, h), hpTex);
            }
            finally
            {
                GUI.color = savedHpColor;
                GUI.matrix = savedHpMatrix;
            }

            if (lastCapacity != hero.playerData.maxHealth)
            {
                lastCapacity = hero.playerData.maxHealth;
                capacityLabel = "/ " + lastCapacity;
            }
            GUI.Label(new Rect(x + w + 2f, y, 48f, h), capacityLabel, StatusStyle());
        }

        private void DrawSoulStatus(HeroController hero)
        {
            var data = hero.playerData;
            if (data == null || data.maxMP < 1) return;
            var soul = (Charge: data.MPCharge, Capacity: data.maxMP, Reserve: data.MPReserve,
                ReserveCapacity: data.MPReserveMax, Limited: data.soulLimited || BossSequenceController.BoundSoul);
            if (soulLabel == null || !lastSoul.Equals(soul))
            {
                lastSoul = soul;
                soulLabel = "SOUL " + soul.Charge + "/" + soul.Capacity;
                if (soul.ReserveCapacity > 0) soulLabel += "  Reserve " + soul.Reserve + "/" + soul.ReserveCapacity;
                if (soul.Limited) soulLabel += "  Limited";
            }
            GUI.Label(new Rect(152f, 642f, 340f, 27f), soulLabel, StatusStyle());
        }

        private GUIStyle StatusStyle() => statusStyle ??
            (statusStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 16 });

        private void DrawOriginalWeaponIcon()
        {
            if (mod.Weapons == null) return;

            string key = MapWeaponKey(mod.Weapons.CurrentWeapon);
            if (!weaponIcons.TryGetValue(key, out Texture2D icon) || icon == null) return;

            float x = 28f;
            float y = 720f - 90f;
            const float size = 38f;

            Color savedColor = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, 0.95f);
                GUI.DrawTexture(new Rect(x, y, size, size), icon);
            }
            finally
            {
                GUI.color = savedColor;
            }
        }

        private static string MapWeaponKey(ModEntry.Weapon weapon)
        {
            switch (weapon)
            {
                case ModEntry.Weapon.Peashooter: return "peashot";
                case ModEntry.Weapon.Spread: return "spread";
                case ModEntry.Weapon.Chaser: return "homing";
                case ModEntry.Weapon.Lobber: return "bouncer";
                case ModEntry.Weapon.Charge: return "charge";
                case ModEntry.Weapon.Roundabout: return "boomerang";
                case ModEntry.Weapon.Crackshot: return "crackshot";
                case ModEntry.Weapon.Converge: return "wide_shot";
                case ModEntry.Weapon.TwistUp: return "upshot";
                default: return "peashot";
            }
        }

        private void DrawNotification(float uiScale)
        {
            if (notificationStyle == null)
            {
                notificationStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                notificationStyle.normal.textColor = new Color(1.0f, 0.92f, 0.55f, 0.95f);
            }

            float virtualWidth = Screen.width / uiScale;
            float alpha = Mathf.Clamp01((notificationExpiry - Time.time) / 0.5f);
            Color savedColor = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect((virtualWidth - 400f) / 2f, 720f - 110f, 400f, 30f), notificationText, notificationStyle);
            }
            finally
            {
                GUI.color = savedColor;
            }
        }
    }
}
