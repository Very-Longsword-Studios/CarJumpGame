using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// PolyTrack-style arcade vehicle orchestrator.
    /// Raycast suspension, acceleration-curve engine, speed-sensitive steering,
    /// high lateral grip, Space powerslide with a grip-snap exit, local downforce
    /// for ramps/loops, air pitch/roll control and landing angle penalties.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeCarController : MonoBehaviour
    {
        // Track solids live on this layer. The chassis safety collider and the
        // suspension rays both hit it; the collider is raised/compact so slab edges
        // cannot scrape it while still catching the car if a wheel ray misses.
        const int TrackLayer = 8;

        [Header("Rig")]
        public Transform[] wheelMounts;
        public Transform[] wheelVisuals;
        public LayerMask groundMask = 1 << 8;

        [Header("Handling profile")]
        public VehicleConfig config;

        public Rigidbody Body { get; private set; }
        public int GroundedWheels { get; private set; }
        public bool IsGrounded => GroundedWheels >= 2;
        public float SpeedKmh => Body != null ? Body.linearVelocity.magnitude * 3.6f : 0f;
        public float ForwardSpeed { get; private set; }
        public float SteerInput => VehicleInputHandler.Steer;
        public bool IsDrifting { get; private set; }
        public float DriftAngle { get; private set; }
        public float DriftTime { get; private set; }
        public float AirTime { get; private set; }
        // Snapshot of the completed jump. Trigger callbacks run after FixedUpdate,
        // where AirTime is cleared, so scorers must read this instead.
        public float LastAirTime { get; private set; }

        // Airborne score is pending until the car lands inside a scoring circle.
        // It combines the height gained over the launch point with the horizontal
        // distance covered, so a bigger, cleaner jump is worth more.
        public bool HasPendingAirScore { get; private set; }
        public bool IsAirborne => !IsGrounded && AirTime > 0.05f;
        public float AirPeakHeight { get; private set; }
        public float AirDistance { get; private set; }
        public int PendingAirScore => HasPendingAirScore
            ? Mathf.RoundToInt((AirPeakHeight * 200f + AirDistance * 8f) / 50f) * 50
            : 0;
        public float RunTime { get; private set; }
        public float MaxHeightReached { get; private set; }
        public bool RunFinished { get; private set; }
        public float BoostFuel { get; private set; }
        public bool BoostActive { get; private set; }

        Rigidbody rb;
        RaycastWheel[] wheels;
        VehicleConfig cfg;
        Vector3 spawnPos;
        Quaternion spawnRot;
        float steerRad;
        float steerAngleCurrent;
        float throttleDrive;
        float upsideTimer;
        bool wasGrounded;
        bool previousHandbrake;
        Vector3 airLaunchPos;
        float groundedScoreClearTimer;
        bool rampBoostAwarded;
        // Filtered A/D input used only while airborne. Raw input snaps to +/-1 and
        // made the car spin; this ramps in/out so air corrections stay precise.
        float airSteer;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            Body = rb;
            spawnPos = transform.position;
            spawnRot = transform.rotation;

            ApplyConfig(config);
            ApplyColliderSetup();
            RebuildWheels();
        }

        public void ApplyRig(VehicleConfig vehicleConfig, LayerMask mask)
        {
            groundMask = mask;
            ApplyConfig(vehicleConfig);
            ApplyColliderSetup();
            RebuildWheels();
            BoostFuel = cfg.boostMaxFuel;
        }

        void ApplyConfig(VehicleConfig vehicleConfig)
        {
            cfg = vehicleConfig != null ? vehicleConfig : ScriptableObject.CreateInstance<VehicleConfig>();
            config = cfg;
            if (rb == null) rb = GetComponent<Rigidbody>();
            rb.mass = cfg.mass;
            rb.centerOfMass = cfg.centerOfMass;
            rb.linearDamping = cfg.linearDamping;
            rb.angularDamping = cfg.angularDragGrounded;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            BoostFuel = Mathf.Clamp(BoostFuel <= 0f ? cfg.boostMaxFuel : BoostFuel, 0f, cfg.boostMaxFuel);
        }

        void ApplyColliderSetup()
        {
            Physics.IgnoreLayerCollision(gameObject.layer, TrackLayer, false);
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                PhysicsMaterial noFriction = new PhysicsMaterial("Car Body (frictionless)")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounciness = 0f,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
                col.material = noFriction;
            }
        }

        public void RebuildWheels()
        {
            int count = wheelMounts != null ? Mathf.Min(wheelMounts.Length, 4) : 0;
            wheels = new RaycastWheel[count];
            for (int i = 0; i < count; i++)
            {
                wheels[i] = new RaycastWheel
                {
                    mount = wheelMounts[i],
                    visual = wheelVisuals != null && i < wheelVisuals.Length ? wheelVisuals[i] : null,
                    front = i < 2
                };
            }
        }

        void Update()
        {
            VehicleInputHandler.Sample();
            if (VehicleInputHandler.ResetPressed) ResetToSpawn();
            if (!RunFinished) RunTime += Time.deltaTime;
        }

        public void SetSpawn(Vector3 position, Quaternion rotation)
        {
            spawnPos = position;
            spawnRot = rotation;
        }

        /// <summary>Transfers the pending jump value to a landing scorer.</summary>
        public int ConsumeAirScore()
        {
            int points = PendingAirScore;
            ClearAirScore();
            return points;
        }

        /// <summary>Discards an unclaimed jump (fall, missed platform, respawn).</summary>
        public void ClearAirScore()
        {
            HasPendingAirScore = false;
            AirPeakHeight = 0f;
            AirDistance = 0f;
            groundedScoreClearTimer = 0f;
        }

        float landingStabilityTimer;
        float takeoffStabilityTimer;
        bool wasFullyGrounded;

        public void ResetToSpawn()
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(spawnPos, spawnRot);
            upsideTimer = 0f;
            DriftTime = 0f;
            AirTime = 0f;
            LastAirTime = 0f;
            airSteer = 0f;
            landingStabilityTimer = 0f;
            takeoffStabilityTimer = 0f;
            wasFullyGrounded = false;
            ClearAirScore();
            IsDrifting = false;
            steerAngleCurrent = 0f;
            throttleDrive = 0f;
            wasGrounded = false;
            previousHandbrake = false;
            rampBoostAwarded = false;
            BoostActive = false;
            BoostFuel = cfg != null ? cfg.boostMaxFuel : 100f;
            RunTime = 0f;
            MaxHeightReached = 0f;
            RunFinished = false;
            VehicleInputHandler.Clear();
            if (wheels != null) foreach (RaycastWheel wheel in wheels) wheel.Reset();
        }

        public void FinishRun()
        {
            if (RunFinished) return;
            RunFinished = true;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            Vector3 up = transform.up;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 vel = rb.linearVelocity;
            ForwardSpeed = Vector3.Dot(vel, fwd);

            // Raw input from the handler; shaping happens here, not in input polling.
            float throttle = VehicleInputHandler.Throttle;
            float brake = throttle > 0f ? 0f : VehicleInputHandler.Brake;
            float steer = VehicleInputHandler.Steer;
            bool handbrakeInput = VehicleInputHandler.Handbrake;
            bool boostPressed = VehicleInputHandler.Boost;
            BoostActive = boostPressed && BoostFuel > 0.1f && !RunFinished && throttle > 0.1f;

            float speedT = Mathf.InverseLerp(0f, cfg.steerAngleSpeed, Mathf.Abs(ForwardSpeed));
            float targetSteerAngle = Mathf.Lerp(cfg.maxSteerAngleLowSpeed,
                cfg.maxSteerAngleHighSpeed, speedT);
            if (handbrakeInput) targetSteerAngle += 6f;
            float hardTurn = Mathf.InverseLerp(0.5f, 1f, Mathf.Abs(steer));
            targetSteerAngle *= Mathf.Lerp(1f, Mathf.Lerp(1f, 0.45f, speedT), hardTurn);
            float steerSlew = Mathf.Lerp(cfg.steerAngleSlew, cfg.steerAngleSlew * 0.35f, hardTurn * speedT);
            steerAngleCurrent = Mathf.MoveTowards(steerAngleCurrent, targetSteerAngle, steerSlew * dt);
            steerRad = steer * steerAngleCurrent * Mathf.Deg2Rad;

            bool handbrake = handbrakeInput && IsGrounded
                && Mathf.Abs(ForwardSpeed) > cfg.driftMinSpeed;
            if (IsGrounded && Mathf.Abs(steer) > 0.8f && Mathf.Abs(ForwardSpeed) > 20f)
            {
                // Scrub a bit of speed in extreme turns to keep control.
                rb.linearVelocity *= 0.995f;
            }

            // On the exact frame the handbrake is released mid-turn, restore rear
            // grip and redirect a portion of the slide into forward momentum.
            bool driftExit = previousHandbrake && !handbrake && Mathf.Abs(steer) > 0.05f
                && Mathf.Abs(ForwardSpeed) > cfg.driftMinSpeed;
            if (driftExit)
            {
                float lateralSpeed = Vector3.Dot(rb.linearVelocity, right);
                rb.linearVelocity -= right * lateralSpeed * cfg.driftExitRedirect;
                rb.linearVelocity += fwd * Mathf.Abs(lateralSpeed) * cfg.driftExitRedirect;
            }
            previousHandbrake = handbrake;

            // Drift read-out for the HUD/camera.
            Vector3 flatVel = Vector3.ProjectOnPlane(vel, Vector3.up);
            Vector3 flatFwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
            DriftAngle = flatVel.sqrMagnitude > 0.01f
                ? Vector3.SignedAngle(flatFwd, flatVel, Vector3.up) : 0f;
            IsDrifting = handbrake && Mathf.Abs(DriftAngle) > 6f;
            DriftTime = IsDrifting ? DriftTime + dt : 0f;

            // Engine: acceleration curve tapers from a strong launch to max speed.
            float curveValue = cfg.accelerationCurve != null
                ? cfg.accelerationCurve.Evaluate(Mathf.Clamp01(ForwardSpeed / cfg.maxSpeed))
                : 1f - Mathf.Clamp01(ForwardSpeed / cfg.maxSpeed);
            float driveAccel = 0f;

            if (brake > 0f && ForwardSpeed > 0.5f)
            {
                throttleDrive = 0f;
                // Strong braking while moving forward.
                rb.AddForceAtPosition(-fwd * cfg.brakeDeceleration * brake * rb.mass,
                    transform.position + up * 0.4f, ForceMode.Force);
            }
            else if (brake > 0f && ForwardSpeed > -cfg.maxReverseSpeed)
            {
                // Reverse only once nearly stopped.
                throttleDrive = 0f;
                driveAccel = -cfg.reverseAcceleration * brake;
            }
            else if (throttle > 0f && ForwardSpeed < (BoostActive ? cfg.boostSpeedCap : cfg.maxSpeed))
            {
                float target = cfg.maxAcceleration * curveValue * throttle;
                throttleDrive = Mathf.MoveTowards(throttleDrive, target,
                    cfg.throttleRiseRate * dt);
                driveAccel = throttleDrive;
            }
            else
            {
                throttleDrive = 0f;
            }

            int grounded = 0;
            Vector3 averageNormal = Vector3.zero;

            // Count contacts before applying drive so thrust is shared only by
            // wheels that can actually put it down. Dividing by a fixed 4 made
            // acceleration collapse whenever a wheel left the ground.
            float rayLength = cfg.restLength + cfg.travel + cfg.wheelRadius;
            int contactWheels = 0;
            for (int i = 0; i < wheels.Length; i++)
            {
                RaycastWheel probe = wheels[i];
                if (probe == null || probe.mount == null) continue;
                if (Physics.Raycast(probe.mount.position, -up, rayLength, groundMask,
                        QueryTriggerInteraction.Ignore))
                    contactWheels++;
            }
            float perWheelDrive = contactWheels > 0 ? driveAccel / contactWheels : 0f;

            for (int i = 0; i < wheels.Length; i++)
            {
                RaycastWheel wheel = wheels[i];
                if (wheel == null || wheel.mount == null) continue;

                float gripMultiplier = 1f;
                if (handbrake)
                    gripMultiplier = (wheel.front ? cfg.frontDriftGrip : cfg.rearDriftGrip)
                        / Mathf.Max(0.01f, cfg.lateralGrip);
                else if (driftExit && !wheel.front)
                    gripMultiplier = cfg.exitGrip / Mathf.Max(0.01f, cfg.lateralGrip);

                float wheelDrive = perWheelDrive;
                if (handbrake && !wheel.front) wheelDrive *= 0.35f;

                wheel.UpdateWheel(rb, cfg, up, fwd, right, steerRad, wheelDrive,
                    gripMultiplier, dt, groundMask);

                if (wheel.grounded)
                {
                    grounded++;
                    averageNormal += wheel.hitNormal;
                }
            }

            GroundedWheels = grounded;
            bool isGrounded = IsGrounded;
            bool fullyGrounded = grounded >= 4;
            averageNormal = grounded > 0 ? (averageNormal / grounded).normalized : up;

            if (BoostActive)
            {
                BoostFuel = Mathf.Max(0f, BoostFuel - cfg.boostDrainPerSecond * dt);
                if (BoostFuel <= 0f) BoostActive = false;
                if (ForwardSpeed < cfg.boostSpeedCap)
                    rb.AddForce(fwd * cfg.boostForce * rb.mass, ForceMode.Force);
                rb.linearVelocity += fwd * 0.01f; // keep NOS responsive
            }
            else
            {
                BoostFuel = Mathf.Min(cfg.boostMaxFuel, BoostFuel + cfg.boostRegenPerSecond * dt);
            }

            // Aerodynamic drag caps runaway speed so jump distances match landings.
            Vector3 hVel = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
            float hSpeed = hVel.magnitude;
            if (hSpeed > 0.1f && cfg.aeroDrag > 0f)
                rb.AddForce(-hVel / hSpeed * (cfg.aeroDrag * hSpeed * hSpeed), ForceMode.Acceleration);

            // Reward ramp jumps with NOS fuel.
            float rampAngle = Vector3.Angle(averageNormal, Vector3.up);
            bool onRamp = isGrounded && rampAngle >= 8f;
            if (onRamp) rampBoostAwarded = false;
            if (!isGrounded && wasGrounded && !rampBoostAwarded && rampAngle >= 6f)
            {
                BoostFuel = Mathf.Min(cfg.boostMaxFuel, BoostFuel + cfg.boostRampRecharge);
                rampBoostAwarded = true;
            }

            // Pre-takeoff: when wheels start unloading at a ramp tip, stabilize early
            // before the car becomes fully airborne and steering/yaw can kick it sideways.
            if (isGrounded && wasFullyGrounded && !fullyGrounded && rampAngle >= 4f && Mathf.Abs(ForwardSpeed) > 5f)
                takeoffStabilityTimer = Mathf.Max(takeoffStabilityTimer, 0.22f);

            // Air trim uses a separate smoothed input. Ground steering keeps its
            // existing direct response; only jumps get the finer treatment.
            if (isGrounded)
            {
                airSteer = 0f;
            }
            else
            {
                float airSteerRate = Mathf.Abs(steer) > 0.01f
                    ? cfg.airSteerResponse
                    : cfg.airSteerReturn;
                if (takeoffStabilityTimer > 0f) airSteerRate *= 0.35f;
                airSteer = Mathf.MoveTowards(airSteer, steer, airSteerRate * dt);
            }

            // Downforce is local, so it also sticks the car to loops and banked walls.
            if (grounded > 0)
            {
                rb.AddForce(-up * cfg.downforceCoefficient * Mathf.Abs(ForwardSpeed),
                    ForceMode.Acceleration);
                float landingGravity = landingStabilityTimer > 0f ? cfg.extraGravity * 1.5f : cfg.extraGravity;
                rb.AddForce(Vector3.down * landingGravity, ForceMode.Acceleration);
            }

            // Always keep air damping active. Previously steering switched back to
            // the much weaker ground damping, so held A/D let rotation accumulate.
            rb.angularDamping = isGrounded ? cfg.angularDragGrounded : cfg.angularDragAir;

            if (isGrounded)
            {
                float yawRate = Vector3.Dot(rb.angularVelocity, up);
                float speedFactor = Mathf.InverseLerp(15f, cfg.maxSpeed, Mathf.Abs(ForwardSpeed));
                float hardTurnGround = Mathf.InverseLerp(0.55f, 1f, Mathf.Abs(steer));
                float turnDamping = cfg.yawDamping * Mathf.Lerp(1f, 2.2f, hardTurnGround * speedFactor);
                float maxYaw = Mathf.Lerp(cfg.maxYawRate, 1.8f, hardTurnGround * speedFactor);

                // Late-landing/takeoff on ramps: some wheels may briefly lose contact
                // while the car is still essentially on the ramp. Don't let one-wheel
                // steering/lateral impulses yaw the car off the ramp edge.
                bool partialRampContact = grounded < 4 && rampAngle >= 4f;
                if (partialRampContact || takeoffStabilityTimer > 0f)
                {
                    turnDamping *= takeoffStabilityTimer > 0f ? 2.4f : 1.8f;
                    maxYaw = Mathf.Min(maxYaw, takeoffStabilityTimer > 0f ? 0.9f : 1.2f);
                    rb.angularVelocity *= 0.985f;
                }

                rb.AddTorque(-up * yawRate * turnDamping, ForceMode.Acceleration);

                Vector3 planarAv = rb.angularVelocity - up * yawRate;
                float cappedYaw = Mathf.Clamp(yawRate, -maxYaw, maxYaw);
                rb.angularVelocity = planarAv + up * cappedYaw;

                // Anti-roll/anti-tip: resist sideways tip on hard turns.
                // Use world-up reference so correction stays stable on ramps.
                Vector3 rightFlat = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
                Vector3 fwdFlat = Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
                if (rightFlat.sqrMagnitude < 0.001f) rightFlat = Vector3.right;
                if (fwdFlat.sqrMagnitude < 0.001f) fwdFlat = Vector3.forward;
                float roll = Vector3.Dot(up, rightFlat);
                float pitch = Vector3.Dot(up, fwdFlat);
                float rollRate = Vector3.Dot(rb.angularVelocity, fwd);
                float pitchRate = Vector3.Dot(rb.angularVelocity, right);
                float speedRoll = Mathf.InverseLerp(20f, cfg.maxSpeed, Mathf.Abs(ForwardSpeed));
                float turnRoll = Mathf.InverseLerp(0.35f, 1f, Mathf.Abs(steer));
                float rollStiff = Mathf.Lerp(45f, 75f, speedRoll * turnRoll);
                rb.AddTorque(-fwd * (roll * rollStiff + rollRate * 10f), ForceMode.Acceleration);
                rb.AddTorque(-right * (pitch * 30f + pitchRate * 6f), ForceMode.Acceleration);

                // Dampen roll/pitch angular velocity harder during fast hard turns.
                Vector3 av = rb.angularVelocity;
                float rollDamp = Mathf.Lerp(0.7f, 0.45f, speedRoll * turnRoll);
                av -= fwd * (Vector3.Dot(av, fwd) * (1f - rollDamp));
                av -= right * (Vector3.Dot(av, right) * 0.35f);
                rb.angularVelocity = av;

                if (!wasGrounded)
                {
                    landingStabilityTimer = 0.45f;
                    float alignment = Vector3.Dot(up, averageNormal);
                    Vector3 horizontal = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
                    Vector3 vertical = rb.linearVelocity - horizontal;

                    // Kill bounce on landing, keep forward momentum controllable.
                    if (vertical.y > 0f) vertical.y *= 0.15f;
                    if (vertical.y < -1f) vertical.y = -1f;

                    if (alignment < cfg.landingAlignmentThreshold)
                    {
                        float penalty = Mathf.Lerp(cfg.landingPenaltyMin, 1f,
                            Mathf.Clamp01(alignment / cfg.landingAlignmentThreshold));
                        horizontal *= penalty;
                    }
                    rb.linearVelocity = horizontal + vertical;
                    rb.angularVelocity *= 0.45f;
                }

                if (landingStabilityTimer > 0f)
                {
                    landingStabilityTimer -= dt;
                    // Extra damping after landing to prevent suspension hop/oscillation.
                    Vector3 avLand = rb.angularVelocity;
                    avLand.x *= 0.85f;
                    avLand.z *= 0.85f;
                    rb.angularVelocity = avLand;
                    Vector3 v = rb.linearVelocity;
                    if (v.y > 0.5f) v.y *= 0.7f;
                    rb.linearVelocity = v;
                }
            }
            else
            {
                // Air control is now an attitude trim, not a spin input. Throttle
                // pitch stays disabled; A/D gently rolls and yaws, while a leveling
                // torque keeps the car square for the landing.
                Vector3 pitch = right * (throttle * cfg.airPitchTorque
                    - brake * cfg.airPitchTorque);
                Vector3 roll = -fwd * (airSteer * cfg.airRollTorque);
                Vector3 yaw = up * (airSteer * cfg.airYawTorque);
                Vector3 level = Vector3.Cross(up, Vector3.up)
                    * (cfg.airLevelStrength * (1f - 0.35f * Mathf.Abs(airSteer)));
                rb.AddTorque(pitch + roll + yaw + level, ForceMode.Acceleration);

                // Cap each axis independently before the total cap. A single total
                // cap still allowed fast roll or yaw on one axis while airborne.
                float yawRate = Vector3.Dot(rb.angularVelocity, up);
                float rollRate = Vector3.Dot(rb.angularVelocity, fwd);
                float pitchRate = Vector3.Dot(rb.angularVelocity, right);
                float yawCap = takeoffStabilityTimer > 0f ? 0.35f : cfg.maxAirYawRate;
                float tiltCap = takeoffStabilityTimer > 0f ? 0.7f : cfg.maxAirTiltRate;
                yawRate = Mathf.Clamp(yawRate, -yawCap, yawCap);
                rollRate = Mathf.Clamp(rollRate, -tiltCap, tiltCap);
                pitchRate = Mathf.Clamp(pitchRate, -tiltCap, tiltCap);
                rb.angularVelocity = up * yawRate + fwd * rollRate + right * pitchRate;

                float maxAng = takeoffStabilityTimer > 0f ? Mathf.Min(1.2f, cfg.maxAirAngularSpeed) : cfg.maxAirAngularSpeed;
                float angularSpeed = rb.angularVelocity.magnitude;
                if (angularSpeed > maxAng)
                    rb.angularVelocity *= maxAng / angularSpeed;
            }
            if (isGrounded)
            {
                LastAirTime = AirTime;
                AirTime = 0f;
                takeoffStabilityTimer = 0f;

                if (!wasGrounded) groundedScoreClearTimer = 0f;

                // If the jump was not claimed by a landing circle, forget it.
                if (HasPendingAirScore)
                {
                    groundedScoreClearTimer += dt;
                    if (groundedScoreClearTimer > 0.75f) ClearAirScore();
                }
            }
            else
            {
                if (wasGrounded)
                {
                    airLaunchPos = transform.position;
                    AirPeakHeight = 0f;
                    AirDistance = 0f;
                    groundedScoreClearTimer = 0f;
                    HasPendingAirScore = true;
                    // Give a short stability window after ramp takeoff so uneven
                    // wheel unload doesn't impart yaw/roll before air trim takes over.
                    takeoffStabilityTimer = wasFullyGrounded ? 0.16f : 0.26f;
                    airSteer *= 0.15f;
                    Vector3 avTakeoff = rb.angularVelocity;
                    avTakeoff.x *= 0.2f;
                    avTakeoff.z *= 0.2f;
                    avTakeoff.y = Mathf.Clamp(avTakeoff.y, -0.45f, 0.45f);
                    rb.angularVelocity = avTakeoff;
                }

                if (takeoffStabilityTimer > 0f)
                {
                    takeoffStabilityTimer -= dt;
                    airSteer = Mathf.MoveTowards(airSteer, 0f, dt * 12f);
                    Vector3 av = rb.angularVelocity;
                    av.x = Mathf.MoveTowards(av.x, 0f, dt * 10f);
                    av.z = Mathf.MoveTowards(av.z, 0f, dt * 10f);
                    av.y = Mathf.Clamp(av.y, -0.6f, 0.6f);
                    rb.angularVelocity = av;

                    // Kill sideways drift imparted by uneven wheel unload at ramp lip.
                    Vector3 rightFlatNow = Vector3.ProjectOnPlane(transform.right, Vector3.up);
                    if (rightFlatNow.sqrMagnitude > 0.0001f)
                    {
                        rightFlatNow.Normalize();
                        float lateral = Vector3.Dot(rb.linearVelocity, rightFlatNow);
                        rb.linearVelocity -= rightFlatNow * (lateral * Mathf.Clamp01(dt * 10f));
                    }
                }

                AirTime += dt;
                Vector3 pos = transform.position;
                float height = pos.y - airLaunchPos.y;
                if (height > AirPeakHeight) AirPeakHeight = height;

                float distance = Vector2.Distance(
                    new Vector2(pos.x, pos.z), new Vector2(airLaunchPos.x, airLaunchPos.z));
                if (distance > AirDistance) AirDistance = distance;
            }
            float heightAboveSpawn = transform.position.y - spawnPos.y;
            if (heightAboveSpawn > MaxHeightReached) MaxHeightReached = heightAboveSpawn;

            wasGrounded = isGrounded;
            wasFullyGrounded = fullyGrounded;

            // Use a world-down probe rather than suspension contact: when inverted,
            // the suspension rays point away from the ground and never report a hit.
            bool nearGround = Physics.Raycast(transform.position + Vector3.up * 0.5f,
                Vector3.down, 4f, groundMask, QueryTriggerInteraction.Ignore);
            if (nearGround && Vector3.Dot(up, Vector3.up) < 0f)
            {
                upsideTimer += dt;
                if (upsideTimer > cfg.upsideDownSeconds) FlipUpright();
            }
            else
            {
                upsideTimer = 0f;
            }

            if (!IsFinite(transform.position) || !IsFinite(rb.linearVelocity)
                || !IsFinite(rb.angularVelocity))
            {
                Debug.LogWarning("[Stunt Yard] Invalid physics state - resetting car.");
                ResetToSpawn();
                return;
            }

            if (transform.position.y < cfg.fallLimitY) ResetToSpawn();
        }

        static bool IsFinite(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        void FlipUpright()
        {
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            foreach (RaycastWheel wheel in wheels) wheel.Reset();
            upsideTimer = 0f;
            LastAirTime = 0f;
            airSteer = 0f;
            ClearAirScore();
        }
    }
}
