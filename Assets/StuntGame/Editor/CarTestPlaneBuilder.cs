#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace StuntGame.Editor
{
    /// <summary>
    /// Builds a flat stylised test plane with one Kenney car, a chase camera and a
    /// launch ramp. Runs automatically once, or from Tools &gt; Stunt Yard.
    /// </summary>
    [InitializeOnLoad]
    public static class CarTestPlaneBuilder
    {
        const string Root = "Assets/StuntGame";
        const string MaterialsFolder = Root + "/Materials";
        const string ScenePath = Root + "/Scenes/CarTestPlane.unity";
        const string ConfigPath = Root + "/VehicleConfig.asset";

        const string CarModel = "Assets/kenney_car-kit/Models/FBX format/race.fbx";
        const string WheelModel = "Assets/kenney_car-kit/Models/FBX format/wheel-default.fbx";
        const string ConeModel = "Assets/kenney_car-kit/Models/FBX format/cone.fbx";

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        static CarTestPlaneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                string scene = Path.Combine(Application.dataPath, "StuntGame/Scenes/CarTestPlane.unity");
                string flag = Path.Combine(Application.dataPath, "StuntGame/.rebuild");
                if (!File.Exists(scene) || File.Exists(flag)) Build();
            };
        }

        [MenuItem("Tools/Stunt Yard/Build Car Test Plane")]
        public static void Build()
        {
            EnsureFolder(Root);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(Root + "/Scenes");
            PrepareMaterials();
            VehicleConfig config = PrepareConfig();

            UnityEngine.SceneManagement.Scene scene =
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.64f, 0.74f, 0.92f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.57f, 0.79f, 0.96f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 190f;

            Transform environment = new GameObject("ENVIRONMENT").transform;
            Transform track = new GameObject("TEST PLANE").transform;

            BuildLighting();
            ChaseCamera chaseCamera = BuildCamera();
            ArcadeCarController car = BuildCar(track, config);

            chaseCamera.car = car;

            BuildPlane(track, environment);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath);

            string flag = Path.Combine(Application.dataPath, "StuntGame/.rebuild");
            if (File.Exists(flag)) File.Delete(flag);

            Debug.Log("[Stunt Yard] Car test plane built at " + ScenePath);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        static void PrepareMaterials()
        {
            Materials.Clear();
            Mat("Grass", new Color(0.33f, 0.76f, 0.42f));
            Mat("Road", new Color(0.20f, 0.24f, 0.34f));
            Mat("White", new Color(0.96f, 0.97f, 1f));
            Mat("Orange", new Color(1f, 0.43f, 0.24f));
            Mat("Yellow", new Color(1f, 0.78f, 0.22f));
            Mat("Cyan", new Color(0.25f, 1f, 0.92f), true);
            Mat("Blue", new Color(0.20f, 0.55f, 0.94f));
            Mat("Purple", new Color(0.48f, 0.36f, 0.86f));
            Mat("Cloud", new Color(1f, 1f, 1f));
        }

        static Material Mat(string name, Color color, bool emissive = false)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", 0.12f);
            material.SetFloat("_Metallic", 0f);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.5f);
            }
            EditorUtility.SetDirty(material);
            Materials[name] = material;
            return material;
        }

        static Material M(string name) => Materials[name];

        static VehicleConfig PrepareConfig()
        {
            VehicleConfig config = AssetDatabase.LoadAssetAtPath<VehicleConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<VehicleConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            EditorUtility.SetDirty(config);
            return config;
        }

        static void BuildLighting()
        {
            GameObject go = new GameObject("Sun");
            go.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.7f;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.65f;
        }

        static ChaseCamera BuildCamera()
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0f, 7f, -180f);
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.57f, 0.79f, 0.96f);
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.15f;
            camera.farClipPlane = 400f;
            go.AddComponent<AudioListener>();
            return go.AddComponent<ChaseCamera>();
        }

        static ArcadeCarController BuildCar(Transform parent, VehicleConfig config)
        {
            GameObject go = new GameObject("PLAYER CAR");
            go.layer = 2;
            go.transform.SetParent(parent);
            // Start at settled ride height so the wheels are already loaded and
            // throttle bites on the very first frame - no drop/bounce on launch.
            go.transform.position = new Vector3(0f, 0.25f, -180f);
            go.transform.rotation = Quaternion.identity;

            go.AddComponent<Rigidbody>();
            BoxCollider collider = go.AddComponent<BoxCollider>();
            // Safety collider sits just above the body. It lightly contacts the
            // road under downforce to stop the visual chassis sinking; the drift
            // pad has no collider (the road below does), so there is no lip to catch.
            collider.center = new Vector3(0f, 0.52f, 0f);
            collider.size = new Vector3(1.7f, 1.0f, 3.4f);

            ArcadeCarController car = go.AddComponent<ArcadeCarController>();
            car.groundMask = ~(1 << 2);
            car.config = config;

            GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel);
            if (carPrefab != null)
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
                visual.name = "Car Body (Kenney race)";
                visual.transform.SetParent(go.transform, false);
                visual.transform.localPosition = new Vector3(0f, -0.26f, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * 1.4f;
                SetLayerRecursive(visual, 2);
                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.name.ToLower().Contains("wheel")) renderer.enabled = false;
                }
            }
            else
            {
                Debug.LogWarning("[Stunt Yard] Car model not found: " + CarModel);
                GameObject fallback = Box("Fallback Body", new Vector3(0f, 0.5f, 0f),
                    new Vector3(1.7f, 0.8f, 3.4f), M("Orange"), go.transform, false);
                fallback.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            }

            Vector3[] mounts =
            {
                new Vector3(-0.82f, 0.72f, 1.22f),
                new Vector3(0.82f, 0.72f, 1.22f),
                new Vector3(-0.82f, 0.72f, -1.22f),
                new Vector3(0.82f, 0.72f, -1.22f)
            };
            GameObject wheelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WheelModel);
            car.wheelMounts = new Transform[4];
            car.wheelVisuals = new Transform[4];

            for (int i = 0; i < 4; i++)
            {
                GameObject mount = new GameObject("Suspension " + i);
                mount.layer = 2;
                mount.transform.SetParent(go.transform, false);
                mount.transform.localPosition = mounts[i];
                car.wheelMounts[i] = mount.transform;

                GameObject pivot = new GameObject("Wheel " + i);
                pivot.layer = 2;
                pivot.transform.SetParent(go.transform, false);
                pivot.transform.localPosition = mounts[i] - Vector3.up * 0.37f;
                car.wheelVisuals[i] = pivot.transform;

                GameObject wheel;
                if (wheelPrefab != null)
                {
                    wheel = (GameObject)PrefabUtility.InstantiatePrefab(wheelPrefab);
                    SetLayerRecursive(wheel, 2);
                }
                else
                {
                    wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(wheel.GetComponent<Collider>());
                }
                wheel.name = "Wheel Mesh";
                wheel.transform.SetParent(pivot.transform, false);
                wheel.transform.localScale = Vector3.one * 1.4f;

                // Kenney wheels have their axle on local X (thin dimension) and the
                // circular face on Y-Z. Align whichever axis is thinnest to X so the
                // wheel rolls forward instead of tumbling, regardless of FBX import axes.
                AlignWheelAxle(wheel);
                Bounds bounds = GetBounds(wheel);
                wheel.transform.localPosition -= pivot.transform.InverseTransformPoint(bounds.center);
            }

            car.SetSpawn(go.transform.position, go.transform.rotation);
            return car;
        }

        static void BuildPlane(Transform track, Transform environment)
        {
            // Large flat stylised platform with a wide road strip and a drift pad.
            Box("Ground Platform", new Vector3(0f, -0.5f, 0f), new Vector3(600f, 1f, 600f), M("Grass"), track);
            Box("Road", new Vector3(0f, 0.08f, 0f), new Vector3(64f, 0.3f, 420f), M("Road"), track);

            // Open asphalt apron around the start: room to slide without leaving the map.
            Box("Drift Pad", new Vector3(0f, 0.08f, -96f), new Vector3(110f, 0.3f, 92f), M("Road"), track, false);

            Box("Edge Left", new Vector3(-31.6f, 0.24f, 0f), new Vector3(0.18f, 0.04f, 420f), M("White"), track, false);
            Box("Edge Right", new Vector3(31.6f, 0.24f, 0f), new Vector3(0.18f, 0.04f, 420f), M("White"), track, false);
            for (float z = -205f; z <= 205f; z += 8f)
                Box("Centre Dash", new Vector3(0f, 0.24f, z), new Vector3(0.24f, 0.04f, 3.4f), M("White"), track, false);

            // Drift-pad outline and slalom cones (visual only, no hard collisions).
            Box("Pad Edge L", new Vector3(-54f, 0.25f, -96f), new Vector3(0.3f, 0.04f, 92f), M("Cyan"), track, false);
            Box("Pad Edge R", new Vector3(54f, 0.25f, -96f), new Vector3(0.3f, 0.04f, 92f), M("Cyan"), track, false);
            for (int i = 0; i < 7; i++)
                AddCone(track, new Vector3(i % 2 == 0 ? -7f : 7f, 0.24f, -128f + i * 11f));

            for (int i = 0; i < 12; i++)
                Box("Start Grid " + i, new Vector3(-16.5f + i * 3f, 0.26f, -180f),
                    new Vector3(3f, 0.05f, 1.8f), i % 2 == 0 ? M("White") : M("Road"), track, false);

            // Boundary bollards make the edge of the test plane readable at speed.
            for (float z = -205f; z <= 205f; z += 10f)
            {
                Box("Bollard L", new Vector3(-34f, 0.55f, z), new Vector3(0.5f, 1.1f, 0.5f),
                    Mathf.RoundToInt(z) % 20 == 0 ? M("Orange") : M("White"), track, false);
                Box("Bollard R", new Vector3(34f, 0.55f, z), new Vector3(0.5f, 1.1f, 0.5f),
                    Mathf.RoundToInt(z) % 20 == 0 ? M("Orange") : M("White"), track, false);
            }

            // Corner markers for scale and style.
            Vector3[] corners =
            {
                new Vector3(-50f, 0.3f, -50f), new Vector3(50f, 0.3f, -50f),
                new Vector3(-50f, 0.3f, 50f), new Vector3(50f, 0.3f, 50f)
            };
            for (int i = 0; i < corners.Length; i++)
                Box("Corner Block " + i, corners[i], new Vector3(1.6f, 0.6f, 1.6f),
                    i % 2 == 0 ? M("Blue") : M("Purple"), track, false);

            // Three launch ramps, left to right: small, medium and large. They all
            // start at the same z, so only the climb and airtime change.
            BuildRamp("Small Ramp", -20f, 14f, 20f, 2.5f, M("Yellow"), track);
            BuildRamp("Medium Ramp", 0f, 16f, 24f, 5f, M("Cyan"), track);
            BuildRamp("Large Ramp", 20f, 18f, 28f, 7.5f, M("Purple"), track);

            // Perimeter walls stop the car from driving or flying off the platform.
            // Tall and thick so even a full-speed impact cannot launch it over.
            Box("Wall North", new Vector3(0f, 12f, 298f), new Vector3(600f, 24f, 4f), M("Blue"), track);
            Box("Wall South", new Vector3(0f, 12f, -298f), new Vector3(600f, 24f, 4f), M("Blue"), track);
            Box("Wall East", new Vector3(298f, 12f, 0f), new Vector3(4f, 24f, 600f), M("Blue"), track);
            Box("Wall West", new Vector3(-298f, 12f, 0f), new Vector3(4f, 24f, 600f), M("Blue"), track);

            // Simple stylised backdrop.
            for (int i = 0; i < 10; i++)
            {
                float angle = i / 10f * Mathf.PI * 2f;
                GameObject hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hill.name = "Hill " + i;
                hill.transform.SetParent(environment);
                hill.transform.position = new Vector3(Mathf.Cos(angle) * 195f, 0f, Mathf.Sin(angle) * 195f);
                hill.transform.localScale = new Vector3(30f, 12f + i % 3 * 4f, 30f);
                Object.DestroyImmediate(hill.GetComponent<Collider>());
                hill.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? M("Purple") : M("Blue");
            }
            for (int i = 0; i < 12; i++)
            {
                Transform cloud = new GameObject("Cloud " + i).transform;
                cloud.SetParent(environment);
                cloud.position = new Vector3(-160f + (i * 81 % 320), 26f + (i % 4) * 6f, -160f + (i * 109 % 320));
                for (int puff = 0; puff < 3; puff++)
                    Box("Puff", new Vector3(puff * 3f - 3f, (puff % 2) * 1f, 0f),
                        new Vector3(6f, 3f, 5f), M("Cloud"), cloud, false);
            }
        }

        static GameObject Box(string name, Vector3 position, Vector3 size, Material material,
            Transform parent, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void AddCone(Transform parent, Vector3 position)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ConeModel);
            GameObject cone;
            if (prefab != null)
            {
                cone = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                cone.transform.SetParent(parent);
                cone.transform.position = position;
                cone.transform.localScale = Vector3.one * 1.6f;
                Collider collider = cone.GetComponentInChildren<Collider>();
                if (collider != null) Object.DestroyImmediate(collider);
            }
            else
            {
                cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = "Fallback Cone";
                cone.transform.SetParent(parent);
                cone.transform.position = position + Vector3.up * 0.5f;
                cone.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
                cone.GetComponent<Renderer>().sharedMaterial = M("Orange");
                Object.DestroyImmediate(cone.GetComponent<Collider>());
            }
            cone.name = "Slalom Cone";
        }

        /// <summary>Striped wedge ramp with a visual lip, starting at z=15.</summary>
        static void BuildRamp(string name, float x, float width, float length, float height,
            Material material, Transform parent)
        {
            const float roadTop = 0.23f;
            const float startZ = 15f;
            float endZ = startZ + length;
            float slope = height / length;

            Wedge(name, width, length, height, new Vector3(x, roadTop, startZ + length * 0.5f),
                material, parent);
            Box(name + " Lip", new Vector3(x, roadTop + height + 0.05f, endZ),
                new Vector3(width, 0.16f, 0.5f), M("Orange"), parent, false);

            float rampAngle = -Mathf.Atan(slope) * Mathf.Rad2Deg;
            for (int i = 0; i < 4; i++)
            {
                float stripeZ = startZ + 4f + i * (length - 8f) / 3f;
                float stripeY = roadTop + (stripeZ - startZ) * slope + 0.05f;
                GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = name + " Stripe " + i;
                stripe.transform.SetParent(parent);
                stripe.transform.position = new Vector3(x, stripeY, stripeZ);
                stripe.transform.rotation = Quaternion.Euler(rampAngle, 0f, 0f);
                stripe.transform.localScale = new Vector3(width - 1f, 0.06f, 0.35f);
                stripe.GetComponent<Renderer>().sharedMaterial = M("White");
                Object.DestroyImmediate(stripe.GetComponent<Collider>());
            }
        }

        /// <summary>Solid triangular-prism wedge with a MeshCollider, rising toward +Z.</summary>
        static GameObject Wedge(string name, float width, float length, float height,
            Vector3 basePosition, Material material, Transform parent)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Vector3[] vertices =
            {
                new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l),
                new Vector3(w, 0f, l), new Vector3(-w, 0f, l),
                new Vector3(-w, height, l), new Vector3(w, height, l)
            };
            int[] triangles =
            {
                0, 4, 5, 0, 5, 1,   // sloped driving surface
                0, 1, 2, 0, 2, 3,   // underside
                3, 2, 5, 3, 5, 4,   // vertical back face
                0, 3, 4,             // left side
                1, 5, 2              // right side
            };

            Mesh mesh = new Mesh { name = name + " Mesh" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = basePosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static void AlignWheelAxle(GameObject wheel)
        {
            Bounds bounds = GetBounds(wheel);
            Vector3 size = bounds.size;

            // The axle is the shortest dimension of the mesh.
            if (size.x <= size.y && size.x <= size.z) return;
            if (size.z <= size.x && size.z <= size.y)
                wheel.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            else
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        static Bounds GetBounds(GameObject go)
        {
            Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }
    }
}
#endif
