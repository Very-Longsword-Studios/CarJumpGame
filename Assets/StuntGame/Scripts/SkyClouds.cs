using UnityEngine;
using UnityEngine.Rendering;

namespace StuntGame
{
    /// <summary>
    /// Spawns a static cloud field after every scene load. This guarantees clouds
    /// in scenes generated before the builder had them, and does nothing when the
    /// scene already contains a cloud field.
    /// </summary>
    public static class SkyClouds
    {
        const string RootName = "SKY - CLOUDS";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (GameObject.Find(RootName) != null || GameObject.Find("Cloud 0") != null) return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return;

            Material material = new Material(shader);
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Smoothness", 0f);

            Transform root = new GameObject(RootName).transform;
            var rng = new System.Random(20261123);

            for (int i = 0; i < 70; i++)
            {
                float x = Mathf.Lerp(-380f, 380f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-650f, 2000f, (float)rng.NextDouble());
                float y = 70f + (float)rng.NextDouble() * 70f;
                float scale = 12f + (float)rng.NextDouble() * 16f;

                Transform cluster = new GameObject("Cloud " + i).transform;
                cluster.SetParent(root);
                cluster.position = new Vector3(x, y, z);

                for (int puff = 0; puff < 4; puff++)
                {
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Puff";
                    go.layer = 2; // Ignore Raycast: never blocks suspension or camera rays.
                    go.transform.SetParent(cluster, false);
                    go.transform.localPosition = new Vector3(
                        (puff - 1.5f) * scale * 0.55f,
                        (puff % 2) * scale * 0.18f,
                        (puff % 2 == 0 ? -1f : 1f) * scale * 0.12f);
                    go.transform.localScale = new Vector3(
                        scale * (0.9f + puff * 0.08f),
                        scale * (0.45f + (puff % 2) * 0.12f),
                        scale * 0.7f);

                    go.GetComponent<Collider>().enabled = false;
                    Renderer renderer = go.GetComponent<Renderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }
        }
    }
}
