using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// Simple speed wind streaks. A procedural ParticleSystem emits forward streaks
    /// around the car when speed is high enough.
    /// </summary>
    public class SpeedWindEffect : MonoBehaviour
    {
        public ArcadeCarController car;
        public float minSpeed = 14f;
        public float maxSpeed = 45f;
        public int maxEmission = 18;

        ParticleSystem ps;
        ParticleSystem.EmissionModule emission;
        ParticleSystem.MainModule main;

        void Awake()
        {
            if (car == null) car = GetComponent<ArcadeCarController>();

            var go = new GameObject("SpeedWind");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.7f, 0.5f);
            go.transform.localRotation = Quaternion.identity;

            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
            main.startColor = new Color(1f, 1f, 1f, 0.12f);
            main.maxParticles = 64;

            emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.2f, 0.9f, 1.6f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.14f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.lifetime = 0.05f;
            trails.dieWithParticles = true;
            trails.sizeAffectsWidth = true;
            trails.inheritParticleColor = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.18f);
            trails.ratio = 0.7f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.8f;
            renderer.velocityScale = 0.05f;
            renderer.trailMaterial = MakeMaterial();
            renderer.material = MakeMaterial();

            ps.Play();
        }

        Material MakeMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.14f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(1f, 1f, 1f, 0.14f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.renderQueue = 3000;
            return mat;
        }

        void Update()
        {
            if (car == null || car.Body == null) { emission.rateOverTime = 0f; return; }

            // Only show wind while actually airborne.
            if (!car.IsAirborne)
            {
                emission.rateOverTime = 0f;
                return;
            }

            float speed = car.Body.linearVelocity.magnitude;
            float t = Mathf.InverseLerp(minSpeed, maxSpeed, speed);
            emission.rateOverTime = Mathf.Lerp(0f, maxEmission, t);

            if (speed > 0.5f)
            {
                Vector3 dir = -car.Body.linearVelocity.normalized;
                ps.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }
    }
}
