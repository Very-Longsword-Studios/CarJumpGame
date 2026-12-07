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
    /// Builds TestBlockOut_1: a blockout stunt course for throttle, torque and
    /// ramp/landing testing. The original CarTestPlane scene is left untouched.
    /// Rebuilds are driven by the .rebuild_testblockout flag.
    /// </summary>
    [InitializeOnLoad]
    public static class TestBlockOutBuilder
    {
        const string Root = "Assets/StuntGame";
        const string MaterialsFolder = Root + "/Materials";
        const string ScenePath = Root + "/Scenes/TestBlockOut_1.unity";
        const string PreviousScenePath = Root + "/Scenes/CarTestPlane.unity";
        const string ConfigPath = Root + "/VehicleConfig.asset";

        const string CarModel = "Assets/kenney_car-kit/Models/FBX format/sedan-sports.fbx";
        const string WheelModel = "Assets/kenney_car-kit/Models/FBX format/wheel-racing.fbx";

        const float RoadTop = 0.23f;
        // Solid course geometry is isolated here so suspension rays and the raised
        // chassis safety collider can target it specifically. Triggers are put back
        // on the default layer after the build.
        const int TrackLayer = 8;

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        static double nextFlagCheck;

        static TestBlockOutBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                string scene = Path.Combine(Application.dataPath, "StuntGame/Scenes/TestBlockOut_1.unity");
                string flag = Path.Combine(Application.dataPath, "StuntGame/.rebuild_testblockout");
                if (!File.Exists(scene) || File.Exists(flag)) Build();
            };

            // Rebuild from the flag without stealing focus or sending keys.
            EditorApplication.update += CheckRebuildFlag;
        }

        static void CheckRebuildFlag()
        {
            if (EditorApplication.timeSinceStartup < nextFlagCheck) return;
            nextFlagCheck = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string flag = Path.Combine(Application.dataPath, "StuntGame/.rebuild_testblockout");
            if (File.Exists(flag)) Build();
        }

        [MenuItem("Tools/Stunt Yard/Build TestBlockOut_1")]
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
            RenderSettings.fogStartDistance = 100f;
            RenderSettings.fogEndDistance = 600f;

            Transform course = new GameObject("TEST BLOCKOUT 1").transform;

            BuildLighting();
            ChaseCamera chaseCamera = BuildCamera();
            ArcadeCarController car = BuildCar(course, config);
            chaseCamera.car = car;

            // Track-only root: the car stays on layer 2 outside this hierarchy.
            Transform track = new GameObject("TRACK").transform;
            track.SetParent(course);
            BuildCourse(track);
            BuildSky(track);

            SetLayerRecursive(track.gameObject, TrackLayer);
            foreach (Collider col in track.GetComponentsInChildren<Collider>())
                if (col.isTrigger) col.gameObject.layer = 0;

            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildSettings();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath);

            string flag = Path.Combine(Application.dataPath, "StuntGame/.rebuild_testblockout");
            if (File.Exists(flag)) File.Delete(flag);

            Debug.Log("[Stunt Yard] TestBlockOut_1 built at " + ScenePath);
        }

        static void SetBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(Path.Combine(Application.dataPath, "StuntGame/Scenes/CarTestPlane.unity")))
                scenes.Add(new EditorBuildSettingsScene(PreviousScenePath, true));
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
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
            Mat("Pit", new Color(0.05f, 0.06f, 0.10f));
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
            go.transform.position = new Vector3(0f, 7f, -430f);
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.57f, 0.79f, 0.96f);
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.15f;
            camera.farClipPlane = 2200f;
            go.AddComponent<AudioListener>();
            return go.AddComponent<ChaseCamera>();
        }

        static ArcadeCarController BuildCar(Transform parent, VehicleConfig config)
        {
            GameObject go = new GameObject("PLAYER CAR");
            go.layer = 2;
            go.transform.SetParent(parent);
            // Spawn on Start Runway. Rest height: ground 0.23 + restLength + wheelRadius - mountY.
            float mountY = 0.72f;
            float spawnY = RoadTop + config.restLength + config.wheelRadius - mountY;
            go.transform.position = new Vector3(0f, spawnY, -500f);
            go.transform.rotation = Quaternion.identity;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = config.mass;
            rb.centerOfMass = config.centerOfMass;
            rb.linearDamping = config.linearDamping;
            rb.angularDamping = config.angularDragGrounded;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.None;
            rb.automaticCenterOfMass = false;

            // Safety collider: compact, raised above road surface so edges don't catch.
            BoxCollider collider = go.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.92f, 0f);
            collider.size = new Vector3(1.6f, 0.5f, 3.2f);

            ArcadeCarController car = go.AddComponent<ArcadeCarController>();
            car.ApplyRig(config, 1 << TrackLayer);

            ScoreHUD scoreHud = go.AddComponent<ScoreHUD>();
            scoreHud.car = car;

            // Visual body: auto-fit to rig dimensions so different Kenney cars can be swapped.
            GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel);
            Bounds bodyBounds = new Bounds(Vector3.zero, new Vector3(1.8f, 0.8f, 4f));
            if (carPrefab != null)
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
                visual.name = "Car Body (Kenney)";
                visual.transform.SetParent(go.transform, false);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localScale = Vector3.one;
                SetLayerRecursive(visual, 2);
                foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
                    if (r.name.ToLower().Contains("wheel")) r.enabled = false;

                Bounds raw = GetBounds(visual);
                Vector3 size = raw.size;
                float scale = Mathf.Min(1.85f / Mathf.Max(0.01f, size.x), 4.2f / Mathf.Max(0.01f, size.z));
                scale = Mathf.Clamp(scale, 0.8f, 3.5f);
                visual.transform.localScale = Vector3.one * scale;

                bodyBounds = GetBounds(visual);
                Vector3 localCenter = go.transform.InverseTransformPoint(bodyBounds.center);
                // Keep body visually above suspension/wheels; slight lift for clearance.
                float targetBottom = 0.22f;
                float bottomDelta = targetBottom - (localCenter.y - bodyBounds.extents.y);
                visual.transform.localPosition += new Vector3(-localCenter.x, bottomDelta, -localCenter.z);
                bodyBounds = GetBounds(visual);

                // Fit collider to body but keep it raised/compact for ramp seams.
                Vector3 bLocalCenter = go.transform.InverseTransformPoint(bodyBounds.center);
                Vector3 bSize = bodyBounds.size;
                collider.size = new Vector3(
                    Mathf.Clamp(bSize.x * 0.72f, 1.3f, 2.0f),
                    0.55f,
                    Mathf.Clamp(bSize.z * 0.78f, 2.6f, 4.4f));
                collider.center = new Vector3(0f, Mathf.Max(0.88f, bLocalCenter.y), 0f);
            }
            else
            {
                Debug.LogWarning("[Stunt Yard] Car model not found: " + CarModel);
            }

            // Wheel mounts: front/rear from body bounds, centered on car X/Z.
            Vector3 bCenterLocal = go.transform.InverseTransformPoint(bodyBounds.center);
            Vector3 bExt = bodyBounds.extents;
            float frontZ = bCenterLocal.z + bExt.z * 0.52f;
            float rearZ = bCenterLocal.z - bExt.z * 0.52f;
            float sideX = Mathf.Clamp(bExt.x * 0.56f, 0.72f, 0.95f);
            Vector3[] mounts =
            {
                new Vector3(-sideX, mountY, frontZ),
                new Vector3(sideX, mountY, frontZ),
                new Vector3(-sideX, mountY, rearZ),
                new Vector3(sideX, mountY, rearZ)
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
                pivot.transform.localPosition = mounts[i] - Vector3.up * (config.restLength - config.travel * 0.5f);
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
                wheel.transform.localRotation = Quaternion.identity;
                wheel.transform.localPosition = Vector3.zero;
                wheel.transform.localScale = Vector3.one;
                AlignWheelAxle(wheel);
                Bounds wb = GetBounds(wheel);
                float wheelDiameter = Mathf.Max(0.01f, Mathf.Max(wb.size.x, wb.size.y, wb.size.z));
                float wheelScale = (config.wheelRadius * 2f) / wheelDiameter;
                wheel.transform.localScale = Vector3.one * wheelScale;
                wb = GetBounds(wheel);
                wheel.transform.localPosition -= pivot.transform.InverseTransformPoint(wb.center);
            }

            DriftTrails driftTrails = go.AddComponent<DriftTrails>();
            driftTrails.car = car;

            SpeedWindEffect wind = go.AddComponent<SpeedWindEffect>();
            wind.car = car;
            LandingDustEffect dust = go.AddComponent<LandingDustEffect>();
            dust.car = car;

            car.SetSpawn(go.transform.position, go.transform.rotation);
            return car;
        }

        static void BuildCourse(Transform course)
        {
            // RAMP-JUMP RUN (rebuilt): a car ramp-jumping game level.
            // Different approach: 6 clear jumps, short catchable gaps, huge landing pads,
            // long runways to build speed, and a small drop onto each pad for forgiveness.
            // (Level only; car/physics/camera unchanged.)
            const float seam = 2f;
            const float wRoad = 90f;
            const float wRamp = 40f;
            const float lip = 0f;

            // --- Launch strip ---
            FloatingRoadZ(course, "Start Runway", 0f, -560f, -120f - seam, wRoad);
            for (float z = -520f; z <= -160f; z += 28f)
                Box("Speed Tick " + z, new Vector3(0f, RoadTop + 0.02f, z),
                    new Vector3(64f, 0.04f, 0.7f), M("White"), course, false);
            Gate("Start Gate", -460f, wRoad - 10f, 10f, course);
            Gate("Speed Gate 1", -360f, wRoad - 10f, 9f, course);
            Gate("Speed Gate 2", -260f, wRoad - 10f, 9f, course);
            Gate("Speed Gate 3", -170f, wRoad - 10f, 9f, course);

            // Jump 1 - Warm Up (gap ~35m, low ramp, huge pad)
            Ramp("Ramp 1 - Warm Up", 0f, -120f, 30f, 3.5f, wRamp, M("Purple"), course, false, 0f, seam, lip);
            Platform("Ramp 1 Pad", 0f, 2.0f, 40f, 86f, 190f, M("Blue"), course, 0f, seam);      // spans -55..135
            Landing("Ramp 1 Target", new Vector3(0f, 2.0f, 40f), 30f, course);
            Gate("Ramp 1 Clear", 40f, wRoad - 12f, 9f, course, 0f, 2.0f);
            DownRamp("Ramp 1 Return", 0f, 135f, 2.0f, 28f, wRamp, M("Purple"), course, seam, seam);
            FloatingRoadZ(course, "Prep 2", 0f, 163f + seam, 360f - seam, wRoad);
            Gate("Prep 2 Gate", 260f, wRoad - 10f, 9f, course);

            // Jump 2 - Easy Step (gap ~36m)
            Ramp("Ramp 2 - Easy Step", 0f, 360f, 34f, 4.5f, wRamp, M("Purple"), course, false, 0f, seam, lip);
            Platform("Ramp 2 Pad", 0f, 3.0f, 530f, 86f, 200f, M("Blue"), course, 0f, seam);     // spans 430..630
            Landing("Ramp 2 Target", new Vector3(0f, 3.0f, 530f), 30f, course);
            Gate("Ramp 2 Clear", 530f, wRoad - 12f, 9f, course, 0f, 3.0f);
            DownRamp("Ramp 2 Return", 0f, 630f, 3.0f, 32f, wRamp, M("Purple"), course, seam, seam);
            FloatingRoadZ(course, "Prep 3", 0f, 662f + seam, 920f - seam, wRoad);
            Gate("Prep 3 Gate", 790f, wRoad - 10f, 9f, course);

            // Jump 3 - Main Jump (gap ~42m)
            Ramp("Ramp 3 - Main Jump", 0f, 920f, 38f, 6.0f, wRamp, M("Purple"), course, false, 0f, seam, lip);
            Platform("Ramp 3 Pad", 0f, 4.5f, 1105f, 88f, 210f, M("Blue"), course, 0f, seam);    // spans 1000..1210
            Landing("Ramp 3 Target", new Vector3(0f, 4.5f, 1105f), 28f, course);
            Gate("Ramp 3 Clear", 1105f, wRoad - 12f, 10f, course, 0f, 4.5f);
            DownRamp("Ramp 3 Return", 0f, 1210f, 4.5f, 36f, wRamp, M("Purple"), course, seam, seam);
            FloatingRoadZ(course, "Prep 4", 0f, 1246f + seam, 1500f - seam, wRoad);
            Gate("Prep 4 Gate", 1370f, wRoad - 10f, 9f, course);

            // Jump 4 - Big Air (gap ~48m)
            Ramp("Ramp 4 - Big Air", 0f, 1500f, 42f, 7.5f, wRamp, M("Purple"), course, false, 0f, seam, lip);
            Platform("Ramp 4 Pad", 0f, 6.0f, 1700f, 88f, 220f, M("Blue"), course, 0f, seam);    // spans 1590..1810
            Landing("Ramp 4 Target", new Vector3(0f, 6.0f, 1700f), 28f, course);
            Gate("Ramp 4 Clear", 1700f, wRoad - 12f, 10f, course, 0f, 6.0f);
            DownRamp("Ramp 4 Return", 0f, 1810f, 6.0f, 40f, wRamp, M("Purple"), course, seam, seam);
            FloatingRoadZ(course, "Prep 5", 0f, 1850f + seam, 2120f - seam, wRoad);
            Gate("Prep 5 Gate", 1985f, wRoad - 10f, 10f, course);

            // Jump 5 - Long Send (gap ~54m)
            Ramp("Ramp 5 - Long Send", 0f, 2120f, 46f, 9.0f, 38f, M("Purple"), course, false, 0f, seam, lip);
            Platform("Ramp 5 Pad", 0f, 7.5f, 2335f, 86f, 230f, M("Blue"), course, 0f, seam);    // spans 2220..2450
            Landing("Ramp 5 Target", new Vector3(0f, 7.5f, 2335f), 26f, course);
            Gate("Ramp 5 Clear", 2335f, wRoad - 12f, 10f, course, 0f, 7.5f);
            DownRamp("Ramp 5 Return", 0f, 2450f, 7.5f, 44f, wRamp, M("Purple"), course, seam, seam);
            FloatingRoadZ(course, "Prep 6", 0f, 2494f + seam, 2760f - seam, wRoad);
            Gate("Prep 6 Gate", 2625f, wRoad - 10f, 10f, course);

            // Jump 6 - Finale (gap ~60m, biggest)
            Ramp("Ramp 6 - Finale", 0f, 2760f, 50f, 10.5f, 38f, M("Purple"), course, false, 0f, seam, lip);
            Platform("Ramp 6 Pad", 0f, 9.0f, 3000f, 86f, 260f, M("Blue"), course, 0f, seam);    // spans 2870..3130
            Landing("Ramp 6 Target", new Vector3(0f, 9.0f, 3000f), 24f, course);
            Gate("Ramp 6 Clear", 3000f, wRoad - 12f, 11f, course, 0f, 9.0f);
            FinishLine(new Vector3(0f, 9.0f, 3040f), 60f, 120f, course, false);
            DownRamp("Ramp 6 Return", 0f, 3130f, 9.0f, 46f, wRamp, M("Purple"), course, seam, seam);
            FloatingRoadZ(course, "Final Runway", 0f, 3176f + seam, 3400f, wRoad);
        }

        /// <summary>Floating driveable slab running along Z. Thick collider prevents tunneling.</summary>
        static void FloatingRoadZ(Transform parent, string name, float x,
            float zStart, float zEnd, float width)
        {
            // Top surface stays at 0.23, but collider is thick/solid.
            Box(name, new Vector3(x, -0.27f, (zStart + zEnd) * 0.5f),
                new Vector3(width, 1f, zEnd - zStart), M("Blue"), parent);
        }

        // Removed: level is now linear along Z. Keep helpers only if needed later.

        /// <summary>
        /// Static cloud field spread across the whole course. Puffs are collider-free
        /// and shadow-free so they never affect driving or lighting performance.
        /// </summary>
        static void BuildSky(Transform parent)
        {
            Transform sky = new GameObject("SKY - CLOUDS").transform;
            sky.SetParent(parent);

            var rng = new System.Random(20261123);
            for (int i = 0; i < 90; i++)
            {
                float x = Mathf.Lerp(-420f, 420f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-650f, 6450f, (float)rng.NextDouble());
                float y = 70f + (float)rng.NextDouble() * 70f;
                float scale = 12f + (float)rng.NextDouble() * 16f;

                Transform cluster = new GameObject("Cloud " + i).transform;
                cluster.SetParent(sky);
                cluster.position = new Vector3(x, y, z);

                for (int puff = 0; puff < 4; puff++)
                {
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Puff";
                    go.transform.SetParent(cluster, false);
                    go.transform.localPosition = new Vector3(
                        (puff - 1.5f) * scale * 0.55f,
                        (puff % 2) * scale * 0.18f,
                        (puff % 2 == 0 ? -1f : 1f) * scale * 0.12f);
                    go.transform.localScale = new Vector3(
                        scale * (0.9f + puff * 0.08f),
                        scale * (0.45f + (puff % 2) * 0.12f),
                        scale * 0.7f);

                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    Renderer renderer = go.GetComponent<Renderer>();
                    renderer.sharedMaterial = M("Cloud");
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }

            // Cloud sea below the floating course. It gives the level height and
            // makes a fall read clearly before the respawn kicks in.
            var belowRng = new System.Random(20261125);
            for (int i = 0; i < 100; i++)
            {
                float x = Mathf.Lerp(-450f, 450f, (float)belowRng.NextDouble());
                float z = Mathf.Lerp(-750f, 6450f, (float)belowRng.NextDouble());
                float y = -22f - (float)belowRng.NextDouble() * 45f;
                float scale = 18f + (float)belowRng.NextDouble() * 22f;

                Transform cluster = new GameObject("Cloud Below " + i).transform;
                cluster.SetParent(sky);
                cluster.position = new Vector3(x, y, z);

                for (int puff = 0; puff < 4; puff++)
                {
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Puff";
                    go.transform.SetParent(cluster, false);
                    go.transform.localPosition = new Vector3(
                        (puff - 1.5f) * scale * 0.55f,
                        (puff % 2) * scale * 0.18f,
                        (puff % 2 == 0 ? -1f : 1f) * scale * 0.12f);
                    go.transform.localScale = new Vector3(
                        scale * (0.9f + puff * 0.08f),
                        scale * (0.45f + (puff % 2) * 0.12f),
                        scale * 0.7f);

                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    Renderer renderer = go.GetComponent<Renderer>();
                    renderer.sharedMaterial = M("Cloud");
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }
        }

        static void Gate(string name, float z, float width, float height, Transform parent,
            float x = 0f, float baseY = RoadTop, float yaw = 0f)
        {
            GameObject trigger = new GameObject(name + " Trigger");
            trigger.transform.SetParent(parent);
            trigger.transform.position = new Vector3(x, baseY + height * 0.5f, z);
            trigger.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            BoxCollider col = trigger.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(width, height, 2f);

            // Gate is now an invisible trigger only - no white posts or crossbar.
            CheckpointGate gate = trigger.AddComponent<CheckpointGate>();
            gate.idleColor = new Color(1f, 0.45f, 0.2f);
            gate.activeColor = new Color(0.25f, 1f, 0.45f);
        }

        static void FinishLine(Vector3 center, float length, float width, Transform parent, bool zebraAcrossWidth = false, float yaw = 0f)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            GameObject trigger = new GameObject("Finish Line");
            trigger.transform.SetParent(parent);
            trigger.transform.position = center + Vector3.up * 2f;
            trigger.transform.rotation = rot;
            BoxCollider col = trigger.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = zebraAcrossWidth
                ? new Vector3(length, 4f, width)
                : new Vector3(length, 4f, width);

            if (zebraAcrossWidth)
            {
                // Zebra cross across platform width at middle (X-run final platform).
                float stripeW = 8f;
                float stripeD = length * 0.35f;
                int count = Mathf.Max(6, Mathf.FloorToInt(width / (stripeW * 2f)));
                float startZ = center.z - (count - 1) * stripeW;
                for (int i = 0; i < count; i++)
                {
                    float z = startZ + i * stripeW * 2f;
                    Vector3 local = new Vector3(0f, 0.06f, z - (center.z));
                    Box("Finish Zebra " + i, center + rot * local,
                        new Vector3(stripeD, 0.04f, stripeW), M("White"), parent, false, rot);
                    Box("Finish Zebra Dark " + i, center + rot * (local + new Vector3(0f, 0f, stripeW)),
                        new Vector3(stripeD, 0.04f, stripeW), M("Road"), parent, false, rot);
                }
            }
            else
            {
                Box("Finish Strip", center + Vector3.up * 0.04f, new Vector3(length, 0.08f, width), M("White"), parent, false, rot);
                for (int i = -3; i <= 3; i++)
                {
                    Box("Finish Mark " + i, center + rot * new Vector3(0f, 0.09f, i * (width / 8f)),
                        new Vector3(length, 0.02f, width / 10f), M("Road"), parent, false, rot);
                }
            }

            trigger.AddComponent<FinishLine>();
        }

        static void Landing(string name, Vector3 center, float radius, Transform parent)
        {
            GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outer.name = name + " Outer";
            outer.transform.SetParent(parent);
            outer.transform.position = center + Vector3.up * 0.03f;
            outer.transform.localScale = new Vector3(radius * 2f, 0.05f, radius * 2f);
            Object.DestroyImmediate(outer.GetComponent<Collider>());
            outer.GetComponent<Renderer>().sharedMaterial = M("White");

            GameObject inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            inner.name = name + " Inner";
            inner.transform.SetParent(parent);
            inner.transform.position = center + Vector3.up * 0.06f;
            inner.transform.localScale = new Vector3(radius, 0.06f, radius);
            Object.DestroyImmediate(inner.GetComponent<Collider>());
            inner.GetComponent<Renderer>().sharedMaterial = M("White");

            GameObject trigger = new GameObject(name + " Trigger");
            trigger.transform.SetParent(parent);
            trigger.transform.position = center + Vector3.up * 2.5f;
            BoxCollider col = trigger.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(radius * 2f, 5f, radius * 2f);

            LandingScorer scorer = trigger.AddComponent<LandingScorer>();
            scorer.radius = radius;
            scorer.parts = new[] { outer.GetComponent<Renderer>(), inner.GetComponent<Renderer>() };
            scorer.idleColor = new Color(0.96f, 0.97f, 1f);
        }

        static GameObject Ramp(string name, float x, float zStart, float length, float height,
            float width, Material material, Transform parent, bool descend = false, float yaw = 0f,
            float leadIn = 1.5f, float leadOut = 0f)
        {
            Vector3 basePosition = new Vector3(x, RoadTop, zStart + length * 0.5f);
            float surfaceYaw = descend ? yaw + 180f : yaw;
            // Plain ramp surface: no decorative stripes. The takeoff edge is the
            // end of the smooth mesh, with no lip or extra objects on it.
            return SmoothRamp(name, width, length, height,
                basePosition, material, parent, surfaceYaw, leadIn, leadOut);
        }

        /// <summary>Smooth descent from a raised platform back down to road level.</summary>
        static GameObject DownRamp(string name, float x, float zHigh, float topY, float length,
            float width, Material material, Transform parent, float leadIn = 1.5f, float leadOut = 1.5f, float yaw = 0f)
        {
            return SmoothRamp(name, width, length, topY - RoadTop,
                new Vector3(x, RoadTop, zHigh + length * 0.5f), material, parent, yaw + 180f, leadIn, leadOut);
        }

        /// <summary>Launch ramp placed at an arbitrary start point and heading.</summary>
        static GameObject RampAt(string name, Vector3 start, Vector3 travelDir, float length,
            float height, float width, Material material, Transform parent)
        {
            Vector3 dir = travelDir.normalized;
            Vector3 basePosition = start + dir * (length * 0.5f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            return SmoothRamp(name, width, length, height, basePosition, material, parent, yaw);
        }

        /// <summary>Descent ramp whose high end is at highPoint and slopes along travelDir.</summary>
        static GameObject DirectionalDownRamp(string name, Vector3 highPoint, Vector3 travelDir,
            float topY, float length, float width, Material material, Transform parent)
        {
            Vector3 dir = travelDir.normalized;
            Vector3 basePosition = highPoint + dir * (length * 0.5f);
            float yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
            return SmoothRamp(name, width, length, topY - RoadTop,
                basePosition, material, parent, yaw);
        }

        /// <summary>Floating raised scoring platform with no supports to a ground plane.</summary>
        static void Platform(string name, float x, float topY, float z, float width, float length,
            Material material, Transform parent, float trimStartZ = 0f, float trimEndZ = 0f)
        {
            // Thick solid platform: top at topY, deep bottom to prevent wheel/ray tunneling.
            float z0 = z - length * 0.5f + trimStartZ;
            float z1 = z + length * 0.5f - trimEndZ;
            float newLength = Mathf.Max(1f, z1 - z0);
            float newCenterZ = (z0 + z1) * 0.5f;
            Box(name, new Vector3(x, topY - 1.5f, newCenterZ),
                new Vector3(width, 3f, newLength), material, parent);
        }

        static float RampHeight(float t, float height)
        {
            // Blend from curved ramp to a flat takeoff at the very end so the tip
            // doesn't keep pitching the car upward/sideways.
            float curved = height * Mathf.Pow(t, 1.35f);
            if (t <= 0.88f) return curved;

            float tipT = Mathf.InverseLerp(0.88f, 1f, t);
            float flat = Mathf.Lerp(height * Mathf.Pow(0.88f, 1.35f), height, tipT);
            return Mathf.Lerp(curved, flat, tipT);
        }

        /// <summary>
        /// Smooth curved launch: flat at the entrance, progressively steeper to a
        /// clean upward exit. No flat wedge or raised lip to scrub off speed.
        /// leadIn/leadOut add flat buffer sections so ramp colliders bridge road
        /// seams instead of butting edge-to-edge against adjacent slabs.
        /// </summary>
        static GameObject SmoothRamp(string name, float width, float length, float height,
            Vector3 basePosition, Material material, Transform parent, float yaw = 0f,
            float leadIn = 1.5f, float leadOut = 0f)
        {
            const int segments = 16;
            float w = width * 0.5f;
            float l = length * 0.5f;
            float zMin = -l - leadIn;
            float zMax = l + leadOut;
            int leadInSegments = leadIn > 0f ? 2 : 0;
            int leadOutSegments = leadOut > 0f ? 2 : 0;
            int totalSegments = leadInSegments + segments + leadOutSegments;

            var topL = new int[totalSegments + 1];
            var topR = new int[totalSegments + 1];
            var botL = new int[totalSegments + 1];
            var botR = new int[totalSegments + 1];
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            Vector3 TopPoint(int i)
            {
                float z;
                float y;
                if (i < leadInSegments)
                {
                    float lt = leadInSegments == 1 ? 1f : i / (float)leadInSegments;
                    z = zMin + (leadIn * lt);
                    y = 0f;
                }
                else if (i <= leadInSegments + segments)
                {
                    float t = (i - leadInSegments) / (float)segments;
                    z = -l + length * t;
                    y = RampHeight(t, height);
                }
                else
                {
                    int j = i - leadInSegments - segments;
                    float lt = leadOutSegments == 1 ? 1f : j / (float)leadOutSegments;
                    z = l + leadOut * lt;
                    y = height;
                }
                return new Vector3(0f, y, z);
            }

            for (int i = 0; i <= totalSegments; i++)
            {
                Vector3 p = TopPoint(i);
                topL[i] = vertices.Count; vertices.Add(new Vector3(-w, p.y, p.z));
                topR[i] = vertices.Count; vertices.Add(new Vector3(w, p.y, p.z));
            }
            for (int i = 0; i <= totalSegments; i++)
            {
                Vector3 p = TopPoint(i);
                float by;
                bool isLeadIn = i < leadInSegments;
                bool isLeadOut = i > leadInSegments + segments;
                if (isLeadIn)
                {
                    // Lead-in sits over the trimmed road gap; keep it thin and above
                    // the road box volume (road top is at local y=0).
                    by = -0.06f;
                }
                else if (isLeadOut)
                {
                    // Lead-out sits over trimmed platform/road gap.
                    by = p.y - 0.06f;
                }
                else
                {
                    float t = (i - leadInSegments) / (float)segments;
                    float endTaper = Mathf.Min(Mathf.Clamp01(t * 4f), Mathf.Clamp01((1f - t) * 4f));
                    by = p.y - 0.08f * Mathf.Max(endTaper, 0.15f);
                    if (p.y <= 0.001f) by = -0.02f;
                }

                if (by < p.y - 0.12f) by = p.y - 0.12f;
                botL[i] = vertices.Count; vertices.Add(new Vector3(-w, by, p.z));
                botR[i] = vertices.Count; vertices.Add(new Vector3(w, by, p.z));
            }

            for (int i = 0; i < totalSegments; i++)
            {
                // Driving surface (upward facing).
                triangles.Add(topL[i]); triangles.Add(topL[i + 1]); triangles.Add(topR[i + 1]);
                triangles.Add(topL[i]); triangles.Add(topR[i + 1]); triangles.Add(topR[i]);

                // Side skirts and underside keep the ramp visually solid.
                triangles.Add(topL[i]); triangles.Add(botL[i]); triangles.Add(botL[i + 1]);
                triangles.Add(topL[i]); triangles.Add(botL[i + 1]); triangles.Add(topL[i + 1]);

                triangles.Add(topR[i]); triangles.Add(topR[i + 1]); triangles.Add(botR[i + 1]);
                triangles.Add(topR[i]); triangles.Add(botR[i + 1]); triangles.Add(botR[i]);

                triangles.Add(botL[i]); triangles.Add(botR[i]); triangles.Add(botR[i + 1]);
                triangles.Add(botL[i]); triangles.Add(botR[i + 1]); triangles.Add(botL[i + 1]);
            }

            Mesh mesh = new Mesh { name = name + " Mesh" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = basePosition;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation
                | MeshColliderCookingOptions.EnableMeshCleaning
                | MeshColliderCookingOptions.WeldColocatedVertices;
            return go;
        }

        static GameObject Box(string name, Vector3 position, Vector3 size, Material material,
            Transform parent, bool collider = true, Quaternion? rotation = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = size;
            if (rotation.HasValue) go.transform.rotation = rotation.Value;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void AlignWheelAxle(GameObject wheel)
        {
            Bounds bounds = GetBounds(wheel);
            Vector3 size = bounds.size;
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
