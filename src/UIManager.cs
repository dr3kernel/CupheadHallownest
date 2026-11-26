using UnityEngine;

namespace CupheadHallownest
{
    /// <summary>
    /// Discreet, non-intrusive HUD manager.
    /// Preserves Hollow Knight's native interface completely,
    /// showing brief, elegant weapon/charm switch notifications without bulky boxes.
    /// </summary>
    internal sealed class UIManager : MonoBehaviour
    {
        private ModEntry mod;
        private GUIStyle notificationStyle;
        private string notificationText = "";
        private float notificationExpiry = 0f;

        internal void Init(ModEntry m)
        {
            mod = m;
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

            Color previous = GUI.color;
            try
            {
                DrawCards(mod.Meter);
                if (Time.time < notificationExpiry && !string.IsNullOrEmpty(notificationText))
                    DrawNotification();
            }
            finally { GUI.color = previous; }
        }

        private static void DrawCards(SuperMeter meter)
        {
            const float width = 14f, height = 20f, spacing = 5f;
            float total = SuperMeter.CardCount * (width + spacing) - spacing;
            float x = (Screen.width - total) * 0.5f;
            float y = Screen.height - 118f;
            for (int i = 0; i < SuperMeter.CardCount; i++)
            {
                GUI.color = new Color(0.10f, 0.08f, 0.07f, 0.88f);
                GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
                float fill = meter.CardFill(i);
                if (fill > 0f)
                {
                    float amount = (height - 2f) * fill;
                    GUI.color = new Color(1f, 0.84f, 0.44f, 1f);
                    GUI.DrawTexture(new Rect(x + 1f, y + height - 1f - amount, width - 2f, amount), Texture2D.whiteTexture);
                }
                x += width + spacing;
            }
        }

        private void DrawNotification()
        {
            if (notificationStyle == null)
            {
                notificationStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                notificationStyle.normal.textColor = new Color(1f, 0.90f, 0.55f, 0.95f);
            }

            float alpha = Mathf.Clamp01((notificationExpiry - Time.time) / 0.5f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect((Screen.width - 400) / 2f, Screen.height - 85, 400, 30), notificationText, notificationStyle);
        }
    }
}
