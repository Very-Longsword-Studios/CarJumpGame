using UnityEngine;

namespace StuntGame
{
    /// <summary>Smooth chase camera with speed-based framing and obstacle pull-in.</summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        public ArcadeCarController car;
        public float distance = 6.2f;
        [Tooltip("Extra distance at full speed.")]
        public float speedPullBack = 0.6f;
        public float height = 3.8f;
        public float lookAhead = 5.5f;
        public float followSharpness = 6f;
        public float aimSharpness = 9f;
        public float fovCruise = 50f;
        public float fovFast = 50f;

        [Header("Throttle framing")]
        [Tooltip("How much closer the camera pulls while W is held.")]
        public float throttlePullIn = 0f;
        [Tooltip("How much lower the camera sits while W is held.")]
        public float throttleDrop = 0f;
        [Tooltip("Extra look-ahead so the view settles directly behind the car.")]
        public float throttleLookAhead = 0f;
        [Tooltip("Seconds to blend into the throttle view.")]
        public float throttleBlendTime = 1f;

        Camera cam;
        Vector3 smoothPosition;
        Vector3 smoothTarget;
        Vector3 smoothForward;
        float throttleBlend;
        bool initialised;

        void Awake()
        {
            cam = GetComponent<Camera>();
        }

        void LateUpdate()
        {
            if (car == null) return;

            Transform t = car.transform;
            float speed = car.Body.linearVelocity.magnitude;
            float speedFactor = Mathf.Clamp01(speed / 45f);

            // Holding W eases the camera into a tighter, lower, directly-behind
            // chase view. Releasing eases back out - no snap or cut.
            float throttleInput = VehicleInputHandler.Throttle;
            float blendTarget = Mathf.Clamp01(throttleInput);
            float blendRate = 1f / Mathf.Max(0.05f, throttleBlendTime);
            throttleBlend = Mathf.MoveTowards(throttleBlend, blendTarget, blendRate * Time.unscaledDeltaTime);

            // Frame from a flattened forward vector. The car can pitch and roll in
            // mid-air; following that tilt swings the camera overhead or underground
            // and makes the view impossible to control.
            Vector3 flatForward = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            Vector3 flatVelocity = Vector3.ProjectOnPlane(car.Body.linearVelocity, Vector3.up);
            if (flatForward.sqrMagnitude < 0.25f && flatVelocity.sqrMagnitude > 1f)
                flatForward = flatVelocity;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
            flatForward.Normalize();

            // Smooth the heading too: during a flip the car's forward can cross
            // vertical and snap to the opposite side, which would otherwise make
            // the camera jump through the car for a frame.
            if (!initialised) smoothForward = flatForward;
            else smoothForward = Vector3.Slerp(smoothForward, flatForward,
                1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            smoothForward.Normalize();

            float camDistance = distance + speedFactor * speedPullBack - throttleBlend * throttlePullIn;
            float camHeight = height + speedFactor * 0.8f - throttleBlend * throttleDrop;
            float camLookAhead = lookAhead + throttleBlend * throttleLookAhead;

            Vector3 desired = t.position - smoothForward * camDistance + Vector3.up * camHeight;
            Vector3 lookAt = t.position + smoothForward * camLookAhead + Vector3.up * 1.1f;

            // Keep camera framing stable; no obstacle pull-in/push-in.
            desired.y = Mathf.Max(desired.y, t.position.y + 0.9f);

            if (!initialised)
            {
                smoothPosition = desired;
                smoothTarget = lookAt;
                initialised = true;
            }

            float dt = Time.unscaledDeltaTime;
            smoothPosition = Vector3.Lerp(smoothPosition, desired, 1f - Mathf.Exp(-followSharpness * dt));
            smoothTarget = Vector3.Lerp(smoothTarget, lookAt, 1f - Mathf.Exp(-aimSharpness * dt));

            transform.position = smoothPosition;
            transform.rotation = Quaternion.LookRotation(smoothTarget - smoothPosition, Vector3.up);

            float targetFov = Mathf.Lerp(fovCruise, fovFast, speedFactor);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-4f * dt));
        }
    }
}
