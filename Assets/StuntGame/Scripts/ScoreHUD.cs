using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// Top-right shows the cumulative score only. While the car is airborne, a
    /// live number floats above it so the player can watch the jump value climb.
    /// Drawn with OnGUI so the blockout needs no canvas or font asset.
    /// </summary>
    public class ScoreHUD : MonoBehaviour
    {
        public ArcadeCarController car;

        GUIStyle titleStyle;
        GUIStyle scoreStyle;
        GUIStyle airStyle;
        GUIStyle airShadowStyle;

        void Awake()
        {
            if (car == null) car = GetComponent<ArcadeCarController>();
        }

        void OnGUI()
        {
            if (car == null) return;
            InitStyles();
            DrawTotal();
            DrawAirNumber();
        }

        void DrawTotal()
        {
            const float width = 240f;
            const float height = 104f;
            Rect box = new Rect(Screen.width - width - 18f, 18f, width, height);
            GUI.Box(box, GUIContent.none);

            float x = box.x + 16f;
            GUI.Label(new Rect(x, box.y + 8f, width - 32f, 18f), "SCORE", titleStyle);
            GUI.Label(new Rect(x, box.y + 26f, width - 32f, 38f),
                LandingScorer.TotalScore.ToString("N0"), scoreStyle);
            string boostText = car.BoostActive ? $"NOS: {car.BoostFuel:0}%  [ACTIVE]" : $"NOS: {car.BoostFuel:0}%";
            GUI.Label(new Rect(x, box.y + 66f, width - 32f, 24f), boostText, titleStyle);
        }

        void DrawAirNumber()
        {
            if (!car.IsAirborne || !car.HasPendingAirScore) return;
            Camera view = Camera.main;
            if (view == null) return;

            Vector3 world = car.transform.position + Vector3.up * 2.7f;
            Vector3 screen = view.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;

            string text = "+" + car.PendingAirScore.ToString("N0");
            const float width = 220f;
            Rect rect = new Rect(screen.x - width * 0.5f,
                Screen.height - screen.y - 42f, width, 40f);

            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height),
                text, airShadowStyle);
            GUI.Label(rect, text, airStyle);
        }

        void InitStyles()
        {
            if (titleStyle != null) return;

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.75f, 0.88f, 1f) }
            };
            scoreStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(1f, 0.86f, 0.28f) }
            };
            airStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.9f, 0.35f) }
            };
            airShadowStyle = new GUIStyle(airStyle);
            airShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        }
    }
}
