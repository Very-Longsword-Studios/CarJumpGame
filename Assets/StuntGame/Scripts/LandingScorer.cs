using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// Landing target. Scores how centred, level and controlled the car's landing
    /// is, then spawns a short floating pop-up. No HUD text is required.
    /// </summary>
    public class LandingScorer : MonoBehaviour
    {
        public static int TotalScore { get; private set; }
        public static int BestScore { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetRun()
        {
            TotalScore = 0;
            BestScore = 0;
            PlayerPrefs.SetInt("StuntYard_BestScore", 0);
            PlayerPrefs.Save();
        }

        public float radius = 12f;
        public Renderer[] parts;
        public Color idleColor = new Color(0.96f, 0.97f, 1f);

        ArcadeCarController activeCar;
        bool scored;
        bool carWasGrounded;
        MaterialPropertyBlock block;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            Paint(idleColor);
        }

        void OnTriggerEnter(Collider other)
        {
            ArcadeCarController car = other.GetComponentInParent<ArcadeCarController>();
            if (car == null) return;
            activeCar = car;
            scored = false;
            carWasGrounded = car.IsGrounded;

            // Catch touchdown that lands grounded inside the circle on entry frame.
            if (car.IsGrounded && car.LastAirTime > 0.05f && car.HasPendingAirScore
                && IsInsideCircle(car.transform.position))
            {
                scored = true;
                Score(car);
            }
        }

        void OnTriggerStay(Collider other)
        {
            ArcadeCarController car = other.GetComponentInParent<ArcadeCarController>();
            if (car == null || car != activeCar || scored) return;

            bool grounded = car.IsGrounded;
            bool inside = IsInsideCircle(car.transform.position);
            // Score on airborne->grounded transition while inside the circle.
            // Also accept if already grounded inside with a pending jump score
            // (handles landing detection timing/micro-bounces).
            if (grounded && inside && car.HasPendingAirScore && car.LastAirTime > 0.05f
                && (!carWasGrounded || car.AirTime == 0f))
            {
                scored = true;
                Score(car);
            }

            carWasGrounded = grounded;
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<ArcadeCarController>() != activeCar) return;
            activeCar = null;
            carWasGrounded = false;
        }

        bool IsInsideCircle(Vector3 position)
        {
            Vector2 delta = new Vector2(position.x - transform.position.x,
                position.z - transform.position.z);
            return delta.sqrMagnitude <= radius * radius;
        }

        void Score(ArcadeCarController car)
        {
            Vector3 center = transform.position;
            Vector2 delta = new Vector2(car.transform.position.x - center.x,
                car.transform.position.z - center.z);
            float accuracy = 1f - Mathf.Clamp01(delta.magnitude / Mathf.Max(1f, radius));

            Vector3 normal = Vector3.up;
            if (Physics.Raycast(car.transform.position + Vector3.up * 0.6f, Vector3.down,
                    out RaycastHit hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                normal = hit.normal;
            float alignment = Mathf.Clamp01(Vector3.Dot(car.transform.up, normal));

            float impact = Mathf.Abs(Vector3.Dot(car.Body.linearVelocity, Vector3.up));
            float softness = 1f - Mathf.Clamp01(impact / 30f) * 0.25f;
            float hang = Mathf.Clamp01(car.LastAirTime / 2f);

            float quality = Mathf.Pow(alignment, 2f) * (0.35f + 0.65f * accuracy)
                * (0.6f + 0.4f * hang) * softness;
            int airBonus = car.ConsumeAirScore();
            int points = Mathf.RoundToInt((300f + 1400f * quality + airBonus) / 50f) * 50;
            TotalScore += points;

            if (TotalScore > BestScore)
            {
                BestScore = TotalScore;
                PlayerPrefs.SetInt("StuntYard_BestScore", BestScore);
                PlayerPrefs.Save();
            }

            string grade;
            Color color;
            if (quality > 0.85f)      { grade = "PERFECT";  color = new Color(1f, 0.85f, 0.25f); }
            else if (quality > 0.68f) { grade = "GOOD";     color = new Color(0.3f, 1f, 0.45f); }
            else if (quality > 0.48f) { grade = "OK";       color = new Color(0.35f, 0.8f, 1f); }
            else if (quality > 0.28f) { grade = "BAD";      color = new Color(1f, 0.55f, 0.25f); }
            else                      { grade = "SUPER BAD"; color = new Color(1f, 0.3f, 0.25f); }

            // The target ring turns orange once the player lands on it. The pop-up
            // keeps its grade colour so the quality read-out is still clear.
            Paint(new Color(1f, 0.43f, 0.24f));

            ScorePopup popup = gameObject.AddComponent<ScorePopup>();
            popup.text = grade + "  +" + points;
            popup.color = color;
            popup.worldPos = car.transform.position + Vector3.up * 2.8f;
        }

        void Paint(Color color)
        {
            if (parts == null) return;
            foreach (Renderer part in parts)
            {
                if (part == null) continue;
                part.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                part.SetPropertyBlock(block);
            }
        }
    }
}
