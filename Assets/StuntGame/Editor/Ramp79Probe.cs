#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace StuntGame.Editor
{
    [InitializeOnLoad]
    public static class Ramp79Probe
    {
        static Ramp79Probe()
        {
            EditorApplication.update += Check;
        }

        static void Check()
        {
            string flag = Path.Combine(Application.dataPath, "StuntGame/.probe_ramp79");
            if (!File.Exists(flag) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Run(); }
            catch (System.Exception ex)
            {
                File.WriteAllText(Path.Combine(Application.dataPath, "StuntGame/.probe_ramp79_result.txt"), "ERR " + ex);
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
            if (car == null) { File.WriteAllText(Path.Combine(Application.dataPath, "StuntGame/.probe_ramp79_result.txt"), "NO CAR"); return; }

            var awake = typeof(ArcadeCarController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            awake?.Invoke(car, null);
            var rb = car.GetComponent<Rigidbody>();
            var mi = typeof(ArcadeCarController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            float oldFall = car.config.fallLimitY;
            car.config.fallLimitY = -100000f;

            // Test ramps 7-9 takeoffs: start on prep runway with forward speed.
            TestRamp(sb, car, rb, mi, "Ramp 7", new Vector3(0f, 0.31f, 3660f), 3760f, 4180f);
            TestRamp(sb, car, rb, mi, "Ramp 8", new Vector3(0f, 0.31f, 4460f), 4560f, 5010f);
            TestRamp(sb, car, rb, mi, "Ramp 9", new Vector3(0f, 0.31f, 5300f), 5400f, 5880f);

            SetInput("Throttle", 0f);
            car.config.fallLimitY = oldFall;
            car.ResetToSpawn();
            Physics.SyncTransforms();
            File.WriteAllText(Path.Combine(Application.dataPath, "StuntGame/.probe_ramp79_result.txt"), sb.ToString());
        }

        static void TestRamp(StringBuilder sb, ArcadeCarController car, Rigidbody rb, MethodInfo mi,
            string name, Vector3 spawnPos, float rampZ, float targetZ)
        {
            car.SetSpawn(spawnPos, Quaternion.identity);
            car.ResetToSpawn();
            Physics.SyncTransforms();
            rb.isKinematic = false;
            rb.WakeUp();
            rb.linearVelocity = Vector3.forward * 28f;

            float maxAbsX = 0f;
            float maxAbsYaw = 0f;
            bool launched = false;
            bool landed = false;
            for (int i = 0; i < 700; i++)
            {
                SetInput("Throttle", 1f);
                SetInput("Brake", 0f);
                SetInput("Steer", 0f);
                SetInputBool("Handbrake", false);
                mi.Invoke(car, null);
                Physics.Simulate(0.02f);

                Vector3 p = car.transform.position;
                Vector3 v = rb.linearVelocity;
                float yaw = Mathf.DeltaAngle(0f, car.transform.eulerAngles.y);
                maxAbsX = Mathf.Max(maxAbsX, Mathf.Abs(p.x));
                maxAbsYaw = Mathf.Max(maxAbsYaw, Mathf.Abs(yaw));

                if (!launched && p.z > rampZ + 20f && !car.IsGrounded) launched = true;
                if (launched && car.IsGrounded && p.z > rampZ + 80f) landed = true;

                if (i % 20 == 0 || (p.z > rampZ - 20f && p.z < rampZ + 120f && i % 5 == 0))
                    sb.AppendLine($"{name} t{i} p={p:F2} v={v:F2} spd={v.magnitude:F1} yaw={yaw:F1} g={car.GroundedWheels} grounded={car.IsGrounded}");

                if (p.y < -5f) { sb.AppendLine($"{name} FELL at t{i} p={p:F2}"); break; }
                if (p.z > targetZ + 40f) { sb.AppendLine($"{name} PASSED target at t{i} p={p:F2}"); break; }
            }

            sb.AppendLine($"{name} end={car.transform.position:F2} maxAbsX={maxAbsX:F2} maxAbsYaw={maxAbsYaw:F2} launched={launched} landed={landed}");
            sb.AppendLine();
        }
    }
}
#endif
