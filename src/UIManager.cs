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
        private const float RowY = 52f;
        private const float RowHeight = 32f;
        private const float StatusY = 94f;
        private const float HealthX = 48f;
        private const float WeaponX = 218f;
        private const float CardsX = 360f;
        private const float CharmX = 514f;
        private const float CharmLabelWidth = 176f;
        private const float MinimumLayoutWidth = CharmX + RowHeight + 6f + CharmLabelWidth + 24f;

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
        private string reserveLabel;
        private int lastGeo = -1;
        private string geoLabel;
        private ModEntry.Weapon? lastWeapon;
        private string weaponLabel;
        private CupheadCharm? lastCharm;
        private Texture2D charmIcon;
        private Rect charmUV, charmRect;
        private string charmLabel;
        private bool renderingFailed;
        private (int Charge, int Capacity, int Reserve, int ReserveCapacity, bool Limited) lastSoul;
        private bool hasCardFrames;

        // Unity keeps the native enabled flags. This component owns only the additional rendering veto.
        private GameCameras cachedCameras;
        private Transform cachedCanvas;
        private bool replacingHealth;
        private readonly List<Renderer> ownedRenderers = new List<Renderer>(48);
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
            if (!CanOwnHud())
            {
                RestoreNativeHud();
                return;
            }

            try
            {
                EnsureAssets();
                if (mod.SuppressNativeHUD.Value)
                    RefreshNativeHud(true);
                else RestoreNativeHud();
            }
            catch (Exception error) { FailRendering(error); }
        }

        private bool CanOwnHud() => !renderingFailed && mod != null && mod.Active && mod.EnableHUD.Value;

        private bool CanDraw(HeroController hero)
        {
            if (!CanOwnHud() || !mod.Meter.IsBound ||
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
            return data != null && data.health >= 0 && data.health <= 9 &&
                   hpTextures != null && hpTextures[data.health] != null;
        }

        private void RefreshNativeHud(bool showHealth)
        {
            var cameras = GameCameras.instance;
            var canvas = cameras != null && cameras.hudCanvas != null ? cameras.hudCanvas.transform : null;
            if (cameras != cachedCameras || canvas != cachedCanvas || replacingHealth != showHealth)
            {
                ResetNativeHud();
                cachedCameras = cameras;
                cachedCanvas = canvas;
                replacingHealth = showHealth;
            }
            for (int i = 0; i < ownedRenderers.Count; i++)
                if (ownedRenderers[i] != null) ownedRenderers[i].forceRenderingOff = true;
            if (cameras == null || Time.unscaledTime < nextHudCheck) return;
            nextHudCheck = Time.unscaledTime + 0.5f;

            var health = showHealth ? canvas?.Find("Health") ?? cameras.soulOrbFSM?.transform.parent?.Find("Health") : null;
            var soul = canvas?.Find("Soul Orb") ?? cameras.soulOrbFSM?.transform;
            var geo = canvas?.Find("Geo Counter");
            for (int i = ownedRenderers.Count - 1; i >= 0; i--)
            {
                var renderer = ownedRenderers[i];
                if (renderer != null)
                {
                    var t = renderer.transform;
                    if (InSubtree(t, health) || InSubtree(t, soul) || InSubtree(t, geo)) continue;
                    renderer.forceRenderingOff = false;
                }
                ownedRenderers.RemoveAt(i);
            }
            // Keep discovery limited to the three counters the mod actually displays.
            SuppressSubtree(health, preserveAcquisitionEffects: true);
            SuppressSubtree(soul, preserveAcquisitionEffects: true);
            SuppressSubtree(geo);
        }

        private static bool InSubtree(Transform t, Transform root) => root != null && (t == root || t.IsChildOf(root));

        private void SuppressSubtree(Transform root, bool preserveAcquisitionEffects = false)
        {
            if (root == null) return;
            root.GetComponentsInChildren(true, discoveredRenderers);
            foreach (var renderer in discoveredRenderers)
            {
                if (renderer == null || renderer.forceRenderingOff) continue;
                if (preserveAcquisitionEffects && IsContextEffect(renderer.transform, root)) continue;
                renderer.forceRenderingOff = true;
                if (!ownedRenderers.Contains(renderer)) ownedRenderers.Add(renderer);
            }
            discoveredRenderers.Clear();
        }

        private static bool IsContextEffect(Transform leaf, Transform root)
        {
            for (var node = leaf; node != null && node != root; node = node.parent)
            {
                string name = node.name;
                if (name.StartsWith("Max Up", StringComparison.Ordinal) ||
                    name.StartsWith("Low Health", StringComparison.Ordinal) ||
                    name == "Fury Particle" || name == "Hive Recovery Blob" || name == "Idle Hive" ||
                    name == "Particle Fill" || (name == "Flash" && node.parent != null &&
                        node.parent.name.StartsWith("Vessel ", StringComparison.Ordinal)))
                    return true;
            }
            return false;
        }

        private void RestoreNativeHud()
        {
            if (ownedRenderers.Count > 0) nextHudCheck = 0f;
            foreach (var renderer in ownedRenderers)
                if (renderer != null) renderer.forceRenderingOff = false;
            ownedRenderers.Clear();
        }

        internal void ResetNativeHud()
        {
            RestoreNativeHud();
            cachedCameras = null;
            cachedCanvas = null;
            nextHudCheck = 0f;
            discoveredRenderers.Clear();
        }

        private void FailRendering(Exception error)
        {
            renderingFailed = true;
            ResetNativeHud();
            mod.Log("CH_HUD_FALLBACK " + error);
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
            try { Paint(); }
            catch (Exception error) { FailRendering(error); }
        }

        private void Paint()
        {
            if (Event.current.type != EventType.Repaint) return;
            var hero = HeroController.SilentInstance;
            if (!CanDraw(hero))
            {
                if (!CanOwnHud() || !mod.SuppressNativeHUD.Value) RestoreNativeHud();
                else RefreshNativeHud(true);
                return;
            }
            EnsureAssets();
            bool exclusive = mod.SuppressNativeHUD.Value && hero.playerData != null;
            bool showHealth = exclusive && CanShowHealth(hero);
            if (!exclusive) RestoreNativeHud();
            else RefreshNativeHud(true);

            TrackHealth(hero);

            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;

            try
            {
                // Keep the 720-high reference scale while reserving room for the entire row.
                float uiScale = Mathf.Min(ScaleSystem.HudScale(Screen.width, Screen.height),
                    Screen.width / MinimumLayoutWidth);
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));

                if (showHealth) DrawOriginalHP(hero);
                else if (exclusive) DrawNumericHealth(hero);
                DrawOriginalCards(mod.Meter);
                DrawWeapon();
                DrawCharm();
                if (exclusive)
                {
                    DrawSpecialHealth(hero);
                    int geo = hero.playerData.geo;
                    if (geoLabel == null || lastGeo != geo) geoLabel = "Geo " + (lastGeo = geo);
                    GUI.Label(new Rect(HealthX, StatusY, 120f, 22f), geoLabel, StatusStyle());
                }
                if (exclusive || mod.ShowSoulStatus?.Value == true) DrawSoulStatus(hero, exclusive);

                if (Time.time < notificationExpiry && !string.IsNullOrEmpty(notificationText))
                    DrawNotification(uiScale);
            }
            finally
            {
                GUI.color = previousColor;
                GUI.matrix = previousMatrix;
            }
        }

        private string specialHealthLabel;
        private string numericHealthLabel;
        private (int Current, int Maximum) lastNumericHealth;
        private (int Blue, bool Joni, bool Hive, bool Bound) lastSpecialHealth;

        private void DrawNumericHealth(HeroController hero)
        {
            var health = (hero.playerData.health, hero.playerData.CurrentMaxHealth);
            if (numericHealthLabel == null || !lastNumericHealth.Equals(health))
            {
                lastNumericHealth = health;
                numericHealthLabel = "HP " + health.health + " / " + health.CurrentMaxHealth;
            }
            GUI.Label(new Rect(HealthX, RowY, 158f, RowHeight), numericHealthLabel, StatusStyle());
        }

        private void DrawSpecialHealth(HeroController hero)
        {
            var data = hero.playerData;
            var status = (data.healthBlue, data.equippedCharm_27, data.equippedCharm_29, BossSequenceController.BoundShell);
            if (!lastSpecialHealth.Equals(status))
            {
                lastSpecialHealth = status;
                specialHealthLabel = (status.healthBlue > 0 ? "Lifeblood +" + status.healthBlue : "") +
                    (status.equippedCharm_27 ? "  Joni" : "") + (status.equippedCharm_29 ? "  Hiveblood" : "") +
                    (status.BoundShell ? "  Shell bound" : "");
            }
            if (!string.IsNullOrEmpty(specialHealthLabel))
                GUI.Label(new Rect(HealthX, StatusY + 54f, 560f, 24f), specialHealthLabel, StatusStyle());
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
                GUI.Label(new Rect(CardsX, RowY, CharmX - CardsX - 6f, RowHeight), cardsLabel, StatusStyle());
                return;
            }

            const float cardW = 20f;
            const float cardH = 30f;
            const float spacing = 18f; // LevelHUDPlayerSuper.cs: private const float SPACE = 18f;
            const float cardY = RowY + (RowHeight - cardH) / 2f;

            bool superReady = meter.Cards >= SuperMeter.CardCount;
            Color savedColor = GUI.color;

            try
            {
                for (int i = 0; i < SuperMeter.CardCount; i++)
                {
                    float fill = meter.CardFill(i);
                    float x = CardsX + i * spacing;

                    // Slot background: dim card back frame (hud_ch_card_flip_0006)
                    if (cardFrames[5] != null)
                    {
                        GUI.color = new Color(0.25f, 0.22f, 0.20f, 0.50f);
                        float backWidth = cardFrames[5].width * (cardH / cardFrames[5].height);
                        GUI.DrawTexture(new Rect(x + (cardW - backWidth) * 0.5f, cardY, backWidth, cardH), cardFrames[5]);
                    }

                    if (fill <= 0f) continue;

                    if (fill < 1f)
                    {
                        // Reveal the rising card through the slot's bottom edge.
                        float visibleH = cardH * fill;
                        float faceWidth = cardFrames[0].width * (cardH / cardFrames[0].height);

                        GUI.color = Color.white;
                        GUI.DrawTextureWithTexCoords(
                            new Rect(x + (cardW - faceWidth) * 0.5f, cardY + cardH - visibleH, faceWidth, visibleH),
                            cardFrames[0], // hud_ch_card_flip_0001 (Face)
                            new Rect(0f, 1f - fill, 1f, fill)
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
                            GUI.DrawTexture(new Rect(curX, cardY, curW, cardH), spinTex);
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

            float x = HealthX;
            float fit = Mathf.Min(78f / hpTex.width, RowHeight / hpTex.height);
            float w = hpTex.width * fit;
            float h = hpTex.height * fit;
            float y = RowY + (RowHeight - h) * .5f;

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

            if (capacityLabel == null || lastCapacity != hero.playerData.CurrentMaxHealth)
            {
                lastCapacity = hero.playerData.CurrentMaxHealth;
                capacityLabel = "/ " + lastCapacity;
            }
            // Leave space for the source badge's full bounce.
            GUI.Label(new Rect(HealthX + 122f, RowY, 42f, RowHeight), capacityLabel, StatusStyle());
        }

        private void DrawSoulStatus(HeroController hero, bool exclusive)
        {
            var data = hero.playerData;
            if (data == null) return;
            var soul = (Charge: data.MPCharge, Capacity: data.maxMP, Reserve: data.MPReserve,
                ReserveCapacity: data.MPReserveMax, Limited: data.soulLimited || BossSequenceController.BoundSoul);
            if (soulLabel == null || !lastSoul.Equals(soul))
            {
                lastSoul = soul;
                soulLabel = "SOUL   " + soul.Charge + " / " + soul.Capacity + (soul.Limited ? "  ·  Limited" : "");
                reserveLabel = soul.ReserveCapacity > 0 ? "Reserve   " + soul.Reserve + " / " + soul.ReserveCapacity : null;
            }
            float x = exclusive ? HealthX + 120f : HealthX;
            const float y = StatusY;
            const float width = 216f;
            GUI.Label(new Rect(x, y, width + 32f, 22f), soulLabel, StatusStyle());
            DrawGauge(x, y + 22f, width, 10f, soul.Charge, soul.Capacity, soul.Limited);
            if (reserveLabel != null)
            {
                DrawGauge(x, y + 35f, width, 6f, soul.Reserve, soul.ReserveCapacity, soul.Limited);
                GUI.Label(new Rect(x + width + 12f, y + 28f, 170f, 20f), reserveLabel, StatusStyle());
            }
        }

        private static void DrawGauge(float x, float y, float width, float height, int value, int capacity, bool limited)
        {
            Color previous = GUI.color;
            try
            {
                GUI.color = new Color(.94f, .85f, .66f, 1f);
                GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
                GUI.color = new Color(.15f, .13f, .14f, 1f);
                GUI.DrawTexture(new Rect(x + 1f, y + 1f, width - 2f, height - 2f), Texture2D.whiteTexture);
                float fill = capacity > 0 ? Mathf.Clamp01((float)value / capacity) : 0f;
                if (fill <= 0f) return;
                GUI.color = limited ? new Color(.80f, .46f, .31f, 1f) : new Color(.39f, .76f, .72f, 1f);
                GUI.DrawTexture(new Rect(x + 1f, y + 1f, (width - 2f) * fill, height - 2f), Texture2D.whiteTexture);
            }
            finally { GUI.color = previous; }
        }

        private void DrawCharm()
        {
            var charm = mod.Charms;
            if (charm == null) return;
            if (lastCharm != charm.ActiveCharm)
            {
                lastCharm = charm.ActiveCharm;
                charmIcon = null;
                charmLabel = charm.GetDisplayName();
                string key;
                switch (charm.ActiveCharm)
                {
                    case CupheadCharm.SmokeBomb: key = "smoke-dash"; break;
                    case CupheadCharm.Coffee: key = "coffee"; break;
                    case CupheadCharm.Heart: key = "hp1"; break;
                    case CupheadCharm.TwinHeart: key = "hp2"; break;
                    case CupheadCharm.PSugar: key = "parry_slapper"; break;
                    case CupheadCharm.Whetstone: key = "parry_attack"; break;
                    case CupheadCharm.HeartRing: key = "healer"; break;
                    default: key = null; break;
                }
                var sprite = key == null ? null : mod.Atlas?.TryExact("equip_icon_charm_" + key + "_0001");
                if (sprite != null && sprite.texture != null && sprite.packingRotation == SpritePackingRotation.None)
                {
                    var uv = sprite.uv;
                    if (uv.Length > 0)
                    {
                        Vector2 min = uv[0], max = uv[0];
                        foreach (var point in uv) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
                        float width = (max.x - min.x) * sprite.texture.width;
                        float height = (max.y - min.y) * sprite.texture.height;
                        if (width > 0f && height > 0f)
                        {
                            charmIcon = sprite.texture;
                            charmUV = new Rect(min.x, min.y, max.x - min.x, max.y - min.y);
                            charmRect = FitIcon(CharmX, width, height);
                        }
                    }
                }
            }
            if (charmIcon != null) GUI.DrawTextureWithTexCoords(charmRect, charmIcon, charmUV);
            GUI.Label(new Rect(CharmX + (charmIcon != null ? RowHeight + 6f : 0f), RowY, CharmLabelWidth, RowHeight),
                charmLabel, StatusStyle());
        }

        private GUIStyle StatusStyle()
        {
            if (statusStyle == null)
            {
                statusStyle = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold, fontSize = 16, alignment = TextAnchor.MiddleLeft
                };
                statusStyle.normal.textColor = new Color(1f, .96f, .86f, 1f);
            }
            return statusStyle;
        }

        private static Rect FitIcon(float x, float width, float height)
        {
            float fit = RowHeight / Mathf.Max(width, height);
            float w = width * fit, h = height * fit;
            return new Rect(x + (RowHeight - w) * .5f, RowY + (RowHeight - h) * .5f, w, h);
        }

        private void DrawWeapon()
        {
            if (mod.Weapons == null) return;
            var weapon = mod.Weapons.CurrentWeapon;
            if (lastWeapon != weapon)
            {
                lastWeapon = weapon;
                weaponLabel = weapon == ModEntry.Weapon.TwistUp ? "Twist-Up" : weapon.ToString();
            }
            var icon = GetWeaponIcon(weapon);
            if (icon != null) GUI.DrawTexture(FitIcon(WeaponX, icon.width, icon.height), icon);
            float x = WeaponX + (icon != null ? RowHeight + 6f : 0f);
            GUI.Label(new Rect(x, RowY, CardsX - x - 6f, RowHeight), weaponLabel, StatusStyle());
        }

        internal Texture2D GetWeaponIcon(ModEntry.Weapon weapon) =>
            weaponIcons.TryGetValue(MapWeaponKey(weapon), out Texture2D icon) ? icon : null;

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
                GUI.Label(new Rect((virtualWidth - 400f) / 2f, Screen.height / uiScale - 110f, 400f, 30f),
                    notificationText, notificationStyle);
            }
            finally
            {
                GUI.color = savedColor;
            }
        }
    }
}
