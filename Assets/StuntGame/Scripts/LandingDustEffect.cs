using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// One-shot dust burst when the car lands after meaningful airtime.
    /// </summary>
    public class LandingDustEffect : MonoBehaviour
    {
        public ArcadeCarController car;
        public float minAirTime = 0.25f;
        public float minImpactSpeed = 4f;

        ParticleSystem ps;
        bool wasGrounded;

        void Awake()
        {
            if (car == null) car = GetComponent<ArcadeCarController>();

            var go = new GameObject("LandingDust");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.1f, 0f);

            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startColor = new Color(0.82f, 0.82f, 0.86f, 0.45f);
            main.gravityModifier = -0.05f;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.8f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.85f, 0.9f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.75f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.1f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = MakeMaterial();
        }

        Material MakeMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.9f, 0.45f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.85f, 0.85f, 0.9f, 0.45f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.renderQueue = 3000;
            return mat;
        }

        void Update()
        {
            if (car == null) return;
            bool grounded = car.IsGrounded;

            if (!wasGrounded && grounded)
            {
                float air = car.LastAirTime;
                float impact = car.Body != null ? Mathf.Abs(Vector3.Dot(car.Body.linearVelocity, Vector3.up)) : 0f;
                if (air >= minAirTime || impact >= minImpactSpeed)
                {
                    Vector3 pos = car.transform.position;
                    pos.y += 0.05f;
                    ps.transform.position = pos;
                    int count = Mathf.Clamp(Mathf.RoundToInt(10f + air * 12f + impact * 1.5f), 10, 40);
                    ps.Emit(count);
                }
            }

            wasGrounded = grounded;
        }
    }
}
