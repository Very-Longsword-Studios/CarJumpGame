using UnityEngine;

namespace StuntGame
{
    /// <summary>Finish line trigger. Shows run summary and spawns confetti once.</summary>
    public class FinishLine : MonoBehaviour
    {
        bool finished;
        GUIStyle titleStyle;
        GUIStyle bodyStyle;
        GUIStyle shadowStyle;
        string summary;

        void OnTriggerEnter(Collider other)
        {
            if (finished) return;
            var car = other.GetComponentInParent<ArcadeCarController>();
            if (car == null) return;
            finished = true;

            car.FinishRun();
            int score = LandingScorer.TotalScore;
            float maxHeight = Mathf.Max(0f, car.MaxHeightReached);
            float time = Mathf.Max(0f, car.RunTime);
            int minutes = Mathf.FloorToInt(time / 60f);
            float seconds = time % 60f;
            string timeText = minutes > 0 ? $"{minutes:00}:{seconds:00.00}" : $"{seconds:0.00}s";

            summary = $"TOTAL SCORE: {score:N0}\nMAX HEIGHT: {maxHeight:0.0}m\nTIME: {timeText}";
            SpawnConfetti(car.transform.position + Vector3.up * 3f);

            ScorePopup popup = gameObject.AddComponent<ScorePopup>();
            popup.text = "FINISH!";
            popup.color = new Color(1f, 0.95f, 0.35f);
            popup.worldPos = car.transform.position + Vector3.up * 3.2f;
            popup.life = 2.5f;
            popup.rise = 0.8f;
        }

        void SpawnConfetti(Vector3 pos)
        {
            var go = new GameObject("FinishConfetti");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.6f;
            main.maxParticles = 300;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.35f, 0.35f), new Color(0.35f, 0.9f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 180) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.3f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                renderer.material = mat;
            }

            // Add color variety with a second burst.
            var ps2Go = new GameObject("FinishConfetti2");
            ps2Go.transform.SetParent(go.transform, false);
            var ps2 = ps2Go.AddComponent<ParticleSystem>();
            var m2 = ps2.main;
            m2.loop = false; m2.duration = 2f;
            m2.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            m2.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
            m2.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            m2.gravityModifier = 0.6f; m2.maxParticles = 200;
            m2.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.9f, 0.25f), new Color(0.4f, 1f, 0.45f));
            var e2 = ps2.emission; e2.rateOverTime = 0f; e2.SetBursts(new[] { new ParticleSystem.Burst(0f, 120) });
            var s2 = ps2.shape; s2.shapeType = ParticleSystemShapeType.Cone; s2.angle = 25f; s2.radius = 0.3f;
            var col2 = ps2.colorOverLifetime; col2.enabled = true; col2.color = g;
            var r2 = ps2Go.GetComponent<ParticleSystemRenderer>();
            r2.renderMode = ParticleSystemRenderMode.Billboard;
            if (shader != null) r2.material = new Material(renderer.material);

            ps.Play();
            ps2.Play();
            Destroy(go, 4f);
        }

        void OnGUI()
        {
            if (!finished || string.IsNullOrEmpty(summary)) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 42, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
                };
                titleStyle.normal.textColor = new Color(1f, 0.93f, 0.35f);
                bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
                };
                bodyStyle.normal.textColor = Color.white;
                shadowStyle = new GUIStyle(bodyStyle);
                shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            }

            float w = 520f;
            float h = 220f;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.18f, w, h);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x, box.y + 18f, w, 50f), "LEVEL COMPLETE", titleStyle);
            GUIStyle bodyShadow = new GUIStyle(bodyStyle) { normal = { textColor = new Color(0, 0, 0, 0.85f) } };
            GUI.Label(new Rect(box.x + 2, box.y + 78f, w, 120f), summary, bodyShadow);
            GUI.Label(new Rect(box.x, box.y + 76f, w, 120f), summary, bodyStyle);
        }
    }
}
