using UnityEngine;

namespace StuntGame
{
    /// <summary>Floating score pop-up drawn with OnGUI, then self-destructs.</summary>
    public class ScorePopup : MonoBehaviour
    {
        public string text;
        public Color color = Color.white;
        public Vector3 worldPos;
        public float life = 1.4f;
        public float rise = 1.6f;

        float age;
        Camera view;
        GUIStyle style;

        void Awake()
        {
            view = Camera.main;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            worldPos += Vector3.up * rise * Time.unscaledDeltaTime;
            if (age >= life) Destroy(this);
        }

        void OnGUI()
        {
            if (view == null || string.IsNullOrEmpty(text)) return;
            Vector3 screen = view.WorldToScreenPoint(worldPos);
            if (screen.z <= 0f) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 28,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
            style.normal.textColor = color;
            style.normal.background = null;

            float fade = 1f - Mathf.Clamp01(age / life);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            float width = 360f;
            float x = screen.x - width * 0.5f;
            float y = Screen.height - screen.y - 24f;

            GUIStyle shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0f, 0f, 0f, fade);
            GUI.Label(new Rect(x + 2f, y + 2f, width, 40f), text, shadow);
            GUI.Label(new Rect(x, y, width, 40f), text, style);
            GUI.color = previous;
        }
    }
}
