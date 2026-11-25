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
            if (mod == null || !mod.Active) return;
            if (GameManager.instance == null || GameManager.instance.isPaused) return;
            if (Time.time >= notificationExpiry || string.IsNullOrEmpty(notificationText)) return;

            if (notificationStyle == null)
            {
                notificationStyle = new GUIStyle(GUI.skin.label);
                notificationStyle.fontSize = 14;
                notificationStyle.fontStyle = FontStyle.Bold;
                notificationStyle.alignment = TextAnchor.MiddleCenter;
                notificationStyle.normal.textColor = new Color(1f, 0.90f, 0.55f, 0.95f);
            }

            float alpha = Mathf.Clamp01((notificationExpiry - Time.time) / 0.5f);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect((Screen.width - 400) / 2f, Screen.height - 85, 400, 30), notificationText, notificationStyle);
            GUI.color = prev;
        }
    }
}
