#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace StuntGame.Editor
{
    [InitializeOnLoad]
    public static class Ramp3Probe
    {
        static Ramp3Probe()
        {
            EditorApplication.update += Check;
        }

        static void Check()
        {
            string flag = Path.Combine(Application.dataPath, "StuntGame/.probe_ramp3");
            if (!File.Exists(flag) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Run(); }
            catch (System.Exception ex)
            {
                File.WriteAllText(Path.Combine(Application.dataPath, "StuntGame/.probe_ramp3_result.txt"), "ERR " + ex);
            }
            finally { try { File.Delete(flag); } catch { } }
        }

        static void SetInput(string name, float value)
        {
            var t = typeof(VehicleInputHandler);
            var f = t.GetField("<" + name + ">k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
                ?? t.GetField(name.ToLowerInvariant(), BindingFlags.Static | BindingFlags.NonPublic)
                ?? t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
            if (f != null) { f.SetValue(null, value); return; }
            var p = t.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            p?.SetValue(null, value);
        }
        static void SetInputBool(string name, bool value)
        {
            var t = typeof(VehicleInputHandler);
            var f = t.GetField("<" + name + ">k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
                ?? t.GetField(name.ToLowerInvariant(), BindingFlags.Static | BindingFlags.NonPublic)
                ?? t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
            if (f != null) { f.SetValue(null, value); return; }
            var p = t.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            p?.SetValue(null, value);
        }

        static void Run()
        {
            var sb = new StringBuilder();
            var car = Object.FindFirstObjectByType<ArcadeCarController>();
            if (car == null) { File.WriteAllText(Path.Combine(Application.dataPath, "StuntGame/.probe_ramp3_result.txt"), "NO CAR"); return; }

            // Inspect ramp 3 and surroundings
            foreach (var name in new[] { "Ramp 3 - Big Air", "Run To Big Air", "Big Air Platform", "Step Up Return", "Run To Step Up", "Step Up Platform" })
            {
                var go = GameObject.Find(name);
                if (go == null) { sb.AppendLine(name + " = MISSING"); continue; }
                var bc = go.GetComponent<BoxCollider>();
                var mc = go.GetComponent<MeshCollider>();
                sb.AppendLine(name + " pos=" + go.transform.position.ToString("F2") + " rot=" + go.transform.eulerAngles.ToString("F1") + " scale=" + go.transform.lossyScale.ToString("F2")
                    + (bc != null ? " box=" + bc.size : "") + (mc != null ? " mesh" : ""));
            }

            // Check all colliders near ramp 3 approach
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (col.isTrigger) continue;
                Vector3 cp = col.ClosestPoint(new Vector3(0f, 0.5f, 590f));
                if (Vector3.Distance(cp, new Vector3(0f, 0.5f, 590f)) < 5f)
                    sb.AppendLine("NEAR590 " + col.gameObject.name + " layer=" + col.gameObject.layer + " p=" + cp.ToString("F2") + " type=" + col.GetType().Name);
            }
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (col.isTrigger) continue;
                Vector3 cp = col.ClosestPoint(new Vector3(28f, 0.5f, 620f));
                if (Vector3.Distance(cp, new Vector3(28f, 0.5f, 620f)) < 3f)
                {
                    sb.AppendLine("NEAR620 " + col.gameObject.name + " layer=" + col.gameObject.layer + " p=" + cp.ToString("F2") + " type=" + col.GetType().Name + " bounds=" + col.bounds.ToString("F2"));
                    if (col is MeshCollider mc) sb.AppendLine("  shared=" + (mc.sharedMesh != null ? mc.sharedMesh.name : "null") + " verts=" + (mc.sharedMesh != null ? mc.sharedMesh.vertexCount : 0) + " convex=" + mc.convex);
                }
            }

            // Drive test
            // Ensure Awake-initialized fields exist in edit mode.
            var awake = typeof(ArcadeCarController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            awake?.Invoke(car, null);
            var rb = car.GetComponent<Rigidbody>();
            var mi = typeof(ArcadeCarController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            float oldFall = car.config.fallLimitY;
            car.config.fallLimitY = -100000f;

            // Test from before ramp 3, centered on ramp x=28
            car.SetSpawn(new Vector3(28f, 0.31f, 560f), Quaternion.identity);
            car.ResetToSpawn();
            Physics.SyncTransforms();
            rb.isKinematic = false; rb.WakeUp();
            // Give initial speed to bypass input system dependency in batch sim
            rb.linearVelocity = Vector3.forward * 25f;

            float minSpd = 999f; float maxSpd = 0f;
            for (int i = 0; i < 500; i++)
            {
                SetInput("Throttle", 1f); SetInput("Brake", 0f); SetInput("Steer", 0f); SetInputBool("Handbrake", false);
                mi.Invoke(car, null);
                Physics.Simulate(0.02f);
                float spd = rb.linearVelocity.magnitude;
                if (spd < minSpd) minSpd = spd;
                if (spd > maxSpd) maxSpd = spd;
                Vector3 p = car.transform.position;
                if (i % 25 == 0 || (p.z > 610f && p.z < 660f && i % 5 == 0))
                    sb.AppendLine($"t{i} p={p:F2} v={rb.linearVelocity:F2} spd={spd:F1} g={car.GroundedWheels} fwdSpd={car.ForwardSpeed:F1} thr={VehicleInputHandler.Throttle:F1}");
                if (p.y < -5f) { sb.AppendLine("FELL at " + i); break; }
                if (p.z > 950f) { sb.AppendLine("PASSED at " + i); break; }
            }
            sb.AppendLine($"minSpd={minSpd:F1} maxSpd={maxSpd:F1} end={car.transform.position:F2}");

            // Also test at x=0 approach
            car.SetSpawn(new Vector3(0f, 0.31f, 560f), Quaternion.identity);
            car.ResetToSpawn();
            Physics.SyncTransforms();
            rb.isKinematic = false; rb.WakeUp();
            for (int i = 0; i < 300; i++)
            {
                SetInput("Throttle", 1f); SetInput("Brake", 0f); SetInput("Steer", 0f); SetInputBool("Handbrake", false);
                mi.Invoke(car, null);
                Physics.Simulate(0.02f);
                Vector3 p = car.transform.position;
                if (i % 25 == 0)
                    sb.AppendLine($"x0 t{i} p={p:F2} spd={rb.linearVelocity.magnitude:F1} g={car.GroundedWheels} thr={VehicleInputHandler.Throttle:F1}");
                if (p.y < -5f) { sb.AppendLine("x0 FELL at " + i); break; }
                if (p.z > 700f) { sb.AppendLine("x0 PASSED z700 at " + i); break; }
            }
            sb.AppendLine($"x0 end={car.transform.position:F2} spd={rb.linearVelocity.magnitude:F1}");

            SetInput("Throttle", 0f);
            car.config.fallLimitY = oldFall;
            car.ResetToSpawn();
            Physics.SyncTransforms();

            File.WriteAllText(Path.Combine(Application.dataPath, "StuntGame/.probe_ramp3_result.txt"), sb.ToString());
        }
    }
}
#endif
