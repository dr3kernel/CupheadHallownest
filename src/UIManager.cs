using System;
using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Authentic Cuphead HUD Manager.
    /// Renders original-fidelity animated playing cards with 3D spin and vertical slide-in,
    /// vintage Cuphead HP counter with dynamic elastic bounce on damage/heal,
    /// and weapon indicator without generic solid rectangles.
    /// </summary>
    internal sealed class UIManager : MonoBehaviour
    {
        private ModEntry mod;
        private GUIStyle notificationStyle;
        private GUIStyle hpStyle;
        private GUIStyle weaponStyle;
        private string notificationText = "";
        private float notificationExpiry = 0f;

        private Texture2D cardBackTex;
        private Texture2D cardFrontTex;
        private Texture2D cardSlotTex;
        private Texture2D hpBadgeTex;

        private int lastHealth = 3;
        private float healthChangeTime = -100f;

        internal void Init(ModEntry m)
        {
            mod = m;
            GenerateProceduralTextures();
        }

        private void GenerateProceduralTextures()
        {
            if (cardBackTex != null) return;

            // 1. Card Slot (Empty silhouette)
            cardSlotTex = new Texture2D(24, 34, TextureFormat.RGBA32, false);
            Color slotColor = new Color(0.08f, 0.06f, 0.05f, 0.75f);
            Color slotBorder = new Color(0.25f, 0.20f, 0.16f, 0.90f);
            for (int y = 0; y < 34; y++)
            {
                for (int x = 0; x < 24; x++)
                {
                    bool border = x == 0 || x == 23 || y == 0 || y == 33;
                    cardSlotTex.SetPixel(x, y, border ? slotBorder : slotColor);
                }
            }
            cardSlotTex.Apply();

            // 2. Card Front (Parchment cream with vintage red/black suit)
            cardFrontTex = new Texture2D(24, 34, TextureFormat.RGBA32, false);
            Color parchment = new Color(0.96f, 0.91f, 0.81f, 1.0f);
            Color cardBorder = new Color(0.12f, 0.09f, 0.08f, 1.0f);
            Color innerGold = new Color(0.82f, 0.65f, 0.25f, 1.0f);
            Color suitRed = new Color(0.72f, 0.14f, 0.12f, 1.0f);

            for (int y = 0; y < 34; y++)
            {
                for (int x = 0; x < 24; x++)
                {
                    bool border = x == 0 || x == 23 || y == 0 || y == 33;
                    bool goldLine = (x == 2 || x == 21) && (y >= 2 && y <= 31) ||
                                    (y == 2 || y == 31) && (x >= 2 && x <= 21);
                    if (border)
                        cardFrontTex.SetPixel(x, y, cardBorder);
                    else if (goldLine)
                        cardFrontTex.SetPixel(x, y, innerGold);
                    else
                    {
                        // Spade / Cup emblem in center
                        int dx = Math.Abs(x - 11);
                        int dy = y - 17;
                        bool emblem = (dy >= -4 && dy <= 4 && dx <= (4 - Math.Abs(dy) / 2)) ||
                                      (dy == -5 && dx <= 1) || (dy == 5 && dx <= 2);
                        cardFrontTex.SetPixel(x, y, emblem ? suitRed : parchment);
                    }
                }
            }
            cardFrontTex.Apply();

            // 3. Card Back (Vintage wine diamond crosshatch)
            cardBackTex = new Texture2D(24, 34, TextureFormat.RGBA32, false);
            Color wineBack = new Color(0.53f, 0.12f, 0.10f, 1.0f);
            Color winePattern = new Color(0.68f, 0.20f, 0.16f, 1.0f);
            for (int y = 0; y < 34; y++)
            {
                for (int x = 0; x < 24; x++)
                {
                    bool border = x == 0 || x == 23 || y == 0 || y == 33;
                    bool pattern = ((x + y) % 4 == 0) || ((x - y) % 4 == 0);
                    if (border)
                        cardBackTex.SetPixel(x, y, cardBorder);
                    else
                        cardBackTex.SetPixel(x, y, pattern ? winePattern : wineBack);
                }
            }
            cardBackTex.Apply();

            // 4. HP Badge Background
            hpBadgeTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Color badgeBg = new Color(0.95f, 0.90f, 0.78f, 0.95f);
            Color badgeOutline = new Color(0.14f, 0.10f, 0.08f, 1.0f);
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    bool b = x <= 1 || x >= 30 || y <= 1 || y >= 30;
                    hpBadgeTex.SetPixel(x, y, b ? badgeOutline : badgeBg);
                }
            }
            hpBadgeTex.Apply();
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

            InitStyles();
            TrackHealth(hero);

            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;

            try
            {
                DrawAuthenticCards(mod.Meter);
                DrawAuthenticHP(hero);
                DrawWeaponBadge();

                if (Time.time < notificationExpiry && !string.IsNullOrEmpty(notificationText))
                    DrawNotification();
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

        private void InitStyles()
        {
            if (hpStyle == null)
            {
                hpStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 22,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                hpStyle.normal.textColor = new Color(0.96f, 0.88f, 0.45f, 1.0f);
            }

            if (weaponStyle == null)
            {
                weaponStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                weaponStyle.normal.textColor = new Color(0.92f, 0.90f, 0.82f, 0.85f);
            }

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
        }

        private void DrawAuthenticCards(SuperMeter meter)
        {
            if (cardFrontTex == null) GenerateProceduralTextures();

            const float cardW = 20f;
            const float cardH = 30f;
            const float spacing = 6f;
            float totalWidth = SuperMeter.CardCount * (cardW + spacing) - spacing;

            float baseX = (Screen.width - totalWidth) * 0.5f;
            float baseY = Screen.height - 72f;

            bool superReady = meter.Cards >= SuperMeter.CardCount;

            for (int i = 0; i < SuperMeter.CardCount; i++)
            {
                float fill = meter.CardFill(i);
                float x = baseX + i * (cardW + spacing);

                // Slot background
                GUI.color = new Color(1f, 1f, 1f, 0.65f);
                GUI.DrawTexture(new Rect(x, baseY, cardW, cardH), cardSlotTex);

                if (fill <= 0f) continue;

                if (fill < 1f)
                {
                    // Vertical slide-in during charge (LevelHUDPlayerSuperCard Y_DIFF = -30f)
                    float slideY = baseY + (1f - fill) * 12f;
                    float visibleH = cardH * fill;

                    GUI.color = new Color(1f, 1f, 1f, 0.90f);
                    GUI.DrawTextureWithTexCoords(
                        new Rect(x, slideY + (cardH - visibleH), cardW, visibleH),
                        cardFrontTex,
                        new Rect(0f, 0f, 1f, fill)
                    );
                }
                else
                {
                    // Card is READY: Authentic 3D spin rotation!
                    float spinSpeed = superReady ? 9f : 5.5f;
                    float spinPhase = Time.time * spinSpeed + i * 0.45f;
                    float cos = Mathf.Cos(spinPhase);
                    float curW = Mathf.Max(2f, Mathf.Abs(cos) * cardW);
                    float curX = x + (cardW - curW) * 0.5f;

                    // Super Art ready golden pulse
                    if (superReady)
                    {
                        float pulse = Mathf.PingPong(Time.time * 4f, 1f);
                        GUI.color = Color.Lerp(Color.white, new Color(1f, 0.88f, 0.25f, 1f), pulse);
                    }
                    else
                    {
                        GUI.color = Color.white;
                    }

                    Texture2D texToDraw = cos >= 0f ? cardFrontTex : cardBackTex;
                    GUI.DrawTexture(new Rect(curX, baseY, curW, cardH), texToDraw);
                }
            }
        }

        private void DrawAuthenticHP(HeroController hero)
        {
            if (hero.playerData == null) return;
            int hp = hero.playerData.health;

            float x = 28f;
            float y = Screen.height - 74f;

            // Elastic bounce on health change (LevelHUDPlayerHealth 2.0x -> 1.0x with easeOutSine)
            float elapsed = Time.time - healthChangeTime;
            float scale = 1.0f;
            if (elapsed >= 0f && elapsed < 0.35f)
            {
                float t = elapsed / 0.35f;
                float ease = Mathf.Sin(t * (Mathf.PI * 0.5f));
                scale = Mathf.Lerp(1.75f, 1.0f, ease);
            }

            Vector2 pivot = new Vector2(x + 35f, y + 16f);
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);

            // Badge Background
            GUI.color = new Color(0.12f, 0.09f, 0.08f, 0.85f);
            GUI.DrawTexture(new Rect(x - 6f, y - 4f, 88f, 38f), hpBadgeTex);

            // Text "HP. X" with shadow
            string text = "HP. " + hp;
            GUI.color = new Color(0.05f, 0.03f, 0.02f, 0.95f);
            GUI.Label(new Rect(x + 4f, y + 2f, 80f, 30f), text, hpStyle);

            GUI.color = elapsed < 0.20f ? Color.white : new Color(0.98f, 0.86f, 0.42f, 1.0f);
            GUI.Label(new Rect(x + 2f, y, 80f, 30f), text, hpStyle);
        }

        private void DrawWeaponBadge()
        {
            if (mod.Weapons == null) return;
            float x = 24f;
            float y = Screen.height - 104f;

            string weaponName = mod.Weapons.CurrentWeapon.ToString().ToUpperInvariant();
            GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.70f);
            GUI.DrawTexture(new Rect(x - 2f, y - 2f, 120f, 22f), cardSlotTex);

            GUI.color = new Color(1.0f, 0.75f, 0.30f, 0.95f);
            GUI.Label(new Rect(x + 4f, y, 115f, 20f), "• " + weaponName, weaponStyle);
        }

        private void DrawNotification()
        {
            float alpha = Mathf.Clamp01((notificationExpiry - Time.time) / 0.5f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect((Screen.width - 400) / 2f, Screen.height - 110, 400, 30), notificationText, notificationStyle);
        }
    }
}
