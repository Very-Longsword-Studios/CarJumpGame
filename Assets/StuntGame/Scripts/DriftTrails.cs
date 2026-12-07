using UnityEngine;
using UnityEngine.Rendering;

namespace StuntGame
{
    /// <summary>
    /// Draws a short dark-grey trail from each rear wheel while the car is drifting.
    /// Uses world-space TrailRenderers so the lines stay on the platform as the car
    /// slides. Trails are cleared on take-off and touchdown so a landing never leaves
    /// stray grey lines behind.
    /// </summary>
    public class DriftTrails : MonoBehaviour
    {
        public ArcadeCarController car;
        public float width = 0.32f;
        public float lifetime = 0.8f;
        public Color color = new Color(0.17f, 0.17f, 0.19f, 0.85f);

        TrailRenderer[] trails;
        bool wasGrounded;
        float landingSuppress;

        void Awake()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            material.renderQueue = 3000;

            trails = new TrailRenderer[2];
            for (int i = 0; i < trails.Length; i++)
            {
                GameObject go = new GameObject(i == 0 ? "Drift Line L" : "Drift Line R");
                go.transform.SetParent(transform, false);
                go.layer = 0;

                TrailRenderer tr = go.AddComponent<TrailRenderer>();
                tr.material = material;
                tr.time = lifetime;
                tr.startWidth = width;
                tr.endWidth = width * 0.55f;
                tr.minVertexDistance = 0.22f;
                tr.emitting = false;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                trails[i] = tr;
            }
        }

        void LateUpdate()
        {
            if (car == null || car.wheelVisuals == null || car.wheelVisuals.Length < 4)
                return;

            bool grounded = car.IsGrounded;
            if (wasGrounded && !grounded)
            {
                // Left the ground: erase any drift segment still fading in.
                ClearTrails();
            }
            else if (!wasGrounded && grounded)
            {
                // Touchdown: give the suspension a moment to settle before lines
                // are allowed again, so landings never draw grey streaks.
                landingSuppress = 0.35f;
                ClearTrails();
            }
            wasGrounded = grounded;

            if (landingSuppress > 0f)
                landingSuppress -= Time.deltaTime;

            bool emit = grounded && landingSuppress <= 0f && car.IsDrifting;
            for (int i = 0; i < trails.Length; i++)
            {
                Transform wheel = car.wheelVisuals[i + 2]; // rear axle
                if (wheel == null) continue;

                Vector3 point = wheel.position;
                point.y += 0.04f;
                trails[i].transform.position = point;

                if (!emit && (!grounded || landingSuppress > 0f))
                {
                    trails[i].emitting = false;
                    trails[i].Clear();
                }
                else
                {
                    trails[i].emitting = emit;
                }
            }
        }

        void ClearTrails()
        {
            if (trails == null) return;
            foreach (TrailRenderer tr in trails)
                if (tr != null) tr.Clear();
        }

        void OnDisable()
        {
            ClearTrails();
        }
    }
}
