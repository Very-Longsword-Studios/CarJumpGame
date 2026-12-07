using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// All tunable vehicle physics parameters. Kept as a ScriptableObject so the
    /// whole handling profile can be duplicated and swapped without recompiling.
    /// </summary>
    [CreateAssetMenu(menuName = "Stunt Yard/Vehicle Config", fileName = "VehicleConfig")]
    public class VehicleConfig : ScriptableObject
    {
        [Header("Body")]
        [Tooltip("Stable mass for spring/damper math and momentum.")]
        public float mass = 1200f;
        public Vector3 centerOfMass = new Vector3(0f, -0.45f, 0f);
        [Tooltip("Minimal base drag; aerodynamic drag is handled in code.")]
        public float linearDamping = 0f;
        [Tooltip("Low while grounded; raised in air when inputs are neutral.")]
        public float angularDragGrounded = 0.8f;
        public float angularDragAir = 1.6f;

        [Header("Engine / Brakes")]
        public float maxSpeed = 78f;
        public float maxReverseSpeed = 16f;
        public float maxAcceleration = 62f;
        [Tooltip("How quickly throttle force rises, in m/s^2 per second. Prevents an instant launch jerk.")]
        public float throttleRiseRate = 200f;
        [Tooltip("Acceleration multiplier across normalised speed (1 = launch, 0 = max speed).")]
        public AnimationCurve accelerationCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        public float brakeDeceleration = 32f;
        public float reverseAcceleration = 10f;
        public float rollingDrag = 0.12f;
        [Tooltip("Quadratic aerodynamic drag (accel per (m/s)^2). Caps runaway speed.")]
        public float aeroDrag = 0f;
        public float extraGravity = 6f;

        [Header("Steering")]
        public float maxSteerAngleLowSpeed = 30f;
        public float maxSteerAngleHighSpeed = 12f;
        public float steerAngleSpeed = 60f;
        // Steering rack speed in degrees/second - low values feel heavy.
        [Tooltip("Steering rack speed in degrees/second - low values feel heavy.")]
        public float steerAngleSlew = 260f;

        [Header("Tire Grip / Drift")]
        [Tooltip("Lateral velocity cancelled per second (higher = more grip).")]
        public float lateralGrip = 4f;
        [Tooltip("Caps tire force per wheel so hard steering cannot spin the chassis.")]
        public float maxTireAccel = 16f;
        [Tooltip("Drive-only per-wheel cap. Must allow full engine pull on 1-2 wheels.")]
        public float maxDriveAccelPerWheel = 48f;
        public float frontDriftGrip = 3.6f;
        public float rearDriftGrip = 1.2f;
        public float exitGrip = 4.4f;
        [Tooltip("Yaw damping and hard cap keep turns controllable at speed.")]
        public float yawDamping = 9f;
        public float maxYawRate = 2.6f;
        [Tooltip("Fraction of lateral speed redirected into forward on drift exit.")]
        public float driftExitRedirect = 0.35f;
        public float driftMinSpeed = 3f;

        [Header("Downforce")]
        [Tooltip("Local-down acceleration per m/s of forward speed - enables loops.")]
        // Kept at 0: extraGravity already supplies ramp stickiness. Any positive
        // value scales with speed and compresses the suspension until the body
        // sinks visibly below the road surface.
        public float downforceCoefficient = 0f;

        [Header("Suspension")]
        public float restLength = 0.95f;
        public float travel = 0.25f;
        public float springStiffness = 28000f;
        public float damperStrength = 4200f;
        public float wheelRadius = 0.42f;

        [Header("Air / Landing")]
        // W/S air pitch is disabled for now; set above zero to re-enable.
        public float airPitchTorque = 0f;
        // Gentle air trim for controllable, stable jumps.
        public float airRollTorque = 1.8f;
        public float airYawTorque = 1.1f;
        [Tooltip("How quickly held A/D trims the car in the air. Lower is finer.")]
        public float airSteerResponse = 4.5f;
        [Tooltip("How quickly air trim returns to centre when A/D is released.")]
        public float airSteerReturn = 7f;
        [Tooltip("Self-righting strength while airborne; keeps landings square.")]
        public float airLevelStrength = 2.4f;
        [Tooltip("Independent caps stop a single axis from spinning the car.")]
        public float maxAirYawRate = 1.2f;
        public float maxAirTiltRate = 1.5f;
        [Tooltip("Hard cap on total angular speed while airborne, in rad/s.")]
        public float maxAirAngularSpeed = 2.0f;
        public float landingAlignmentThreshold = 0.72f;
        public float landingPenaltyMin = 0.5f;

        [Header("Recovery")]
        public float upsideDownSeconds = 1.5f;
        public float fallLimitY = -20f;

        [Header("Boost / NOS")]
        public float boostMaxFuel = 100f;
        public float boostDrainPerSecond = 34f;
        public float boostRegenPerSecond = 6f;
        public float boostForce = 42f;
        public float boostSpeedCap = 92f;
        public float boostRampRecharge = 35f;
    }
}
