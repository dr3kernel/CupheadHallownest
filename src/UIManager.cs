using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Authentic Cuphead HUD Manager.
    /// Eliminates all procedural drawing.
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

        private int lastHealth = 3;
        private float healthChangeTime = -100f;
        private bool texturesLoaded = false;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;

            var others = FindObjectsOfType<UIManager>();
            foreach (var other in others)
            {
                if (other != this) Destroy(other);
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private float nextHudCheck = 0f;
        private Renderer[] cachedHealthRenderers;
        private Renderer[] cachedSoulRenderers;

        private void LateUpdate()
        {
            if (mod == null || !mod.Active || !mod.EnableHUD.Value || !mod.SuppressNativeHUD.Value) return;
            EnforceNativeHUDSuppression();
        }

        private void EnforceNativeHUDSuppression()
        {
            try
            {
                if (GameCameras.instance == null) return;

                if (Time.time >= nextHudCheck || cachedHealthRenderers == null || cachedSoulRenderers == null)
                {
                    nextHudCheck = Time.time + 0.5f;
                    Transform cachedHealth = null;
                    if (GameCameras.instance.hudCanvas != null)
                        cachedHealth = GameCameras.instance.hudCanvas.transform.Find("Health");
                    if (cachedHealth == null && GameCameras.instance.soulOrbFSM != null && GameCameras.instance.soulOrbFSM.transform.parent != null)
                        cachedHealth = GameCameras.instance.soulOrbFSM.transform.parent.Find("Health");
                    if (cachedHealth != null)
                        cachedHealthRenderers = cachedHealth.GetComponentsInChildren<Renderer>(true);

                    if (GameCameras.instance.soulOrbFSM != null)
                    {
                        cachedSoulRenderers = GameCameras.instance.soulOrbFSM.GetComponentsInChildren<Renderer>(true);
                    }
                }

                if (cachedHealthRenderers != null)
                {
                    for (int i = 0; i < cachedHealthRenderers.Length; i++)
                    {
                        var r = cachedHealthRenderers[i];
                        if (r != null && r.enabled) r.enabled = false;
                    }
                }

                if (cachedSoulRenderers != null)
                {
                    for (int i = 0; i < cachedSoulRenderers.Length; i++)
                    {
                        var r = cachedSoulRenderers[i];
                        if (r != null && r.enabled) r.enabled = false;
                    }
                }
            }
            catch { }
        }

        internal void Init(ModEntry m)
        {
            mod = m;
            LoadOriginalHUDTextures();
        }

        private void LoadOriginalHUDTextures()
        {
            if (texturesLoaded) return;

            string hudDir = "";
            string[] possibleDirs = new string[]
            {
                @"C:\Users\andre\.gemini\antigravity\scratch\Cuphead-Hallownest\OriginalAssets\hud",
                Path.Combine(Application.dataPath, @"Managed\OriginalAssets\hud"),
                @"C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\OriginalAssets\hud"
            };

            foreach (var dir in possibleDirs)
            {
                if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "hud_ch_card_flip_0001.png")))
                {
                    hudDir = dir;
                    break;
                }
            }

            if (string.IsNullOrEmpty(hudDir))
            {
                if (mod != null) mod.Log("CH_HUD_WARNING: Original HUD directory not found.");
                return;
            }

            // 1. Load Card Flip frames (0001 to 0006)
            cardFrames = new Texture2D[6];
            for (int i = 0; i < 6; i++)
            {
                string path = Path.Combine(hudDir, $"hud_ch_card_flip_{i + 1:D4}.png");
                cardFrames[i] = LoadTexture(path);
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

            texturesLoaded = true;
            if (mod != null) mod.Log("CH_HUD_LOADED | Successfully loaded authentic Studio MDHR HUD sprites.");
        }

        private static Texture2D LoadTexture(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            ImageConversion.LoadImage(tex, bytes);
            return tex;
        }

        internal void ShowNotification(string text, float duration = 2.0f)
        {
            notificationText = text;
            notificationExpiry = Time.time + duration;
        }

        private void OnGUI()
        {
            if (mod == null || !mod.Active || !mod.EnableHUD.Value || Event.current.type != EventType.Repaint) return;
            if (GameManager.instance == null || GameManager.instance.isPaused || !mod.Meter.IsBound) return;
            var hero = HeroController.SilentInstance;
            if (!ModEntry.Applies(hero) || hero.cState == null || hero.cState.dead || hero.cState.transitioning ||
                hero.cState.hazardDeath || hero.cState.hazardRespawning ||
                !hero.acceptingInput || hero.controlReqlinquished) return;

            if (!texturesLoaded) LoadOriginalHUDTextures();

            TrackHealth(hero);

            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;

            try
            {
                // Set reference virtual resolution to 1280x720 (Cuphead native canvas reference resolution)
                float uiScale = Screen.height / 720f;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));

                DrawOriginalHP(hero);
                DrawOriginalCards(mod.Meter);
                DrawOriginalWeaponIcon();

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
            if (cardFrames == null || cardFrames[0] == null) return;

            const float cardW = 20f;
            const float cardH = 30f;
            const float spacing = 18f; // LevelHUDPlayerSuper.cs: private const float SPACE = 18f;

            // Positioned at bottom-left next to HP badge in 720p virtual space
            float startX = 112f;
            float baseY = 720f - 46f;

            bool superReady = meter.Cards >= SuperMeter.CardCount;
            Color savedColor = GUI.color;

            try
            {
                for (int i = 0; i < SuperMeter.CardCount; i++)
                {
                    float fill = meter.CardFill(i);
                    float x = startX + i * spacing;

                    // Slot background: dim card back frame (hud_ch_card_flip_0006)
                    if (cardFrames[5] != null)
                    {
                        GUI.color = new Color(0.25f, 0.22f, 0.20f, 0.65f);
                        GUI.DrawTexture(new Rect(x, baseY, cardW, cardH), cardFrames[5]);
                    }

                    if (fill <= 0f) continue;

                    if (fill < 1f)
                    {
                        // Vertical slide-in during charge (LevelHUDPlayerSuperCard Y_DIFF = -30f)
                        float slideY = baseY + (1f - fill) * 16f;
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
                            float pulse = Mathf.PingPong(Time.time * 4f, 1f);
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
        }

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
