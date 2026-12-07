using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// One wheel of the raycast suspension. Owns its spring/damper ray, lateral
    /// and longitudinal tire friction, drive force and wheel visual placement.
    /// </summary>
    [System.Serializable]
    public class RaycastWheel
    {
        public Transform mount;
        public Transform visual;
        public bool front;

        [System.NonSerialized] public bool grounded;
        [System.NonSerialized] public Vector3 hitPoint;
        [System.NonSerialized] public Vector3 hitNormal;
        [System.NonSerialized] public float currentLength;
        [System.NonSerialized] public float lastSpringForce;

        float previousLength;
        bool lengthInitialised;
        float spin;

        public void Reset()
        {
            previousLength = 0f;
            lengthInitialised = false;
            grounded = false;
            spin = 0f;
            currentLength = 0f;
            lastSpringForce = 0f;
        }

        /// <summary>
        /// Runs one fixed-step wheel update. All force magnitudes are converted
        /// from acceleration to force with mass so the profile is mass-independent.
        /// </summary>
        public void UpdateWheel(Rigidbody rb, VehicleConfig cfg, Vector3 up, Vector3 fwd,
            Vector3 right, float steerRad, float driveAccel, float gripMultiplier,
            float dt, LayerMask groundMask)
        {
            float rayLength = cfg.restLength + cfg.travel + cfg.wheelRadius;
            Vector3 origin = mount.position;

            grounded = Physics.Raycast(origin, -up, out RaycastHit hit, rayLength,
                groundMask, QueryTriggerInteraction.Ignore);
            float length = grounded ? hit.distance : rayLength;
            Vector3 pointVelocity = grounded ? rb.GetPointVelocity(hit.point) : rb.GetPointVelocity(origin - up * (cfg.restLength + cfg.wheelRadius));
            if (grounded)
            {
                hitPoint = hit.point;
                hitNormal = hit.normal;
            }

            if (grounded)
            {
                if (!lengthInitialised)
                {
                    previousLength = length;
                    lengthInitialised = true;
                }

                float suspensionLength = Mathf.Clamp(length - cfg.wheelRadius, 0f, cfg.restLength + cfg.travel);
                float compression = Mathf.Clamp01((cfg.restLength - suspensionLength) / Mathf.Max(0.01f, cfg.travel));
                float compressionSpeed = (previousLength - length) / Mathf.Max(dt, 0.0001f);
                previousLength = length;

                // Damping resists compression and rebound; clamp to prevent landing bounce.
                float damper = Mathf.Clamp(compressionSpeed * cfg.damperStrength, -3500f, 4500f);
                float springForce = compression * cfg.springStiffness + damper;
                float maxSpring = rb.mass * 40f;
                springForce = Mathf.Clamp(springForce, 0f, maxSpring);
                lastSpringForce = springForce;
                Vector3 suspDir = hitNormal.sqrMagnitude > 0.01f ? hitNormal : up;
                rb.AddForceAtPosition(suspDir * springForce, origin, ForceMode.Force);

                Vector3 wheelFwd = fwd;
                Vector3 wheelRight = right;
                if (front)
                {
                    wheelFwd = (fwd * Mathf.Cos(steerRad) + right * Mathf.Sin(steerRad)).normalized;
                    wheelRight = Vector3.Cross(up, wheelFwd).normalized;
                }

                float lateralSpeed = Vector3.Dot(pointVelocity, wheelRight);
                float lateralAccel = Mathf.Clamp(-lateralSpeed * cfg.lateralGrip * gripMultiplier,
                    -cfg.maxTireAccel, cfg.maxTireAccel);
                // Apply at contact patch - below COM this resists outward rollover.
                // Applying above COM (at mount) creates a tipping moment on hard turns.
                rb.AddForceAtPosition(wheelRight * lateralAccel * rb.mass, hitPoint, ForceMode.Force);

                Vector3 drivePoint = rb.worldCenterOfMass;
                float rollSpeed = Vector3.Dot(pointVelocity, wheelFwd);
                float rollAccel = -rollSpeed * cfg.rollingDrag;
                rb.AddForceAtPosition(wheelFwd * rollAccel * rb.mass, drivePoint, ForceMode.Force);
                rb.AddForceAtPosition(wheelFwd * Mathf.Clamp(driveAccel,
                    -cfg.maxDriveAccelPerWheel, cfg.maxDriveAccelPerWheel) * rb.mass,
                    drivePoint, ForceMode.Force);
            }
            else
            {
                lengthInitialised = false;
            }

            // Wheel visual: sit on contact patch, steer front wheels, spin with wheel-forward speed.
            Vector3 wheelForward = fwd;
            if (front)
                wheelForward = (fwd * Mathf.Cos(steerRad) + right * Mathf.Sin(steerRad)).normalized;

            Vector3 wheelWorld = grounded
                ? hitPoint + hitNormal * cfg.wheelRadius
                : origin - up * cfg.restLength;

            if (visual != null)
            {
                visual.position = wheelWorld;
                Vector3 spinVel = grounded ? rb.GetPointVelocity(wheelWorld) : rb.linearVelocity;
                float spinSpeed = Vector3.Dot(spinVel, wheelForward);
                spin += spinSpeed / Mathf.Max(0.01f, cfg.wheelRadius) * dt * Mathf.Rad2Deg;

                Vector3 lookUp = Mathf.Abs(Vector3.Dot(wheelForward, up)) > 0.98f ? Vector3.up : up;
                visual.rotation = Quaternion.LookRotation(wheelForward, lookUp);

                Transform mesh = visual.childCount > 0 ? visual.GetChild(0) : null;
                if (mesh != null)
                {
                    Vector3 e = mesh.localEulerAngles;
                    mesh.localRotation = Quaternion.Euler(spin, e.y, e.z);
                }
            }
        }
    }
}
