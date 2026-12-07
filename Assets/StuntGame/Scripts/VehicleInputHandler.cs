using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StuntGame
{
    /// <summary>
    /// Raw input polling for the vehicle. Per the spec there is deliberately no
    /// smoothing here - acceleration, steering and drift response are shaped in
    /// the physics controller instead.
    /// </summary>
    public static class VehicleInputHandler
    {
        public static float Throttle { get; private set; }
        public static float Brake { get; private set; }
        public static float Steer { get; private set; }
        public static bool Handbrake { get; private set; }
        public static bool Boost { get; private set; }
        public static bool ResetPressed { get; private set; }

        public static void Sample()
        {
            float throttle = 0f;
            float brake = 0f;
            float steer = 0f;
            bool handbrake = false;
            bool boost = false;
            bool reset = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle = 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brake = 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                handbrake = kb.spaceKey.isPressed;
                boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                reset = kb.rKey.wasPressedThisFrame;
            }
#else
            float vertical = Input.GetAxisRaw("Vertical");
            throttle = Mathf.Max(0f, vertical);
            brake = Mathf.Max(0f, -vertical);
            steer = Input.GetAxisRaw("Horizontal");
            handbrake = Input.GetKey(KeyCode.Space);
            boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            reset = Input.GetKeyDown(KeyCode.R);
#endif

            // Throttle always wins. A stray or lingering brake reading must never
            // cut in on the first frame the player presses W.
            if (throttle > 0f) brake = 0f;

            Throttle = Mathf.Clamp01(throttle);
            Brake = Mathf.Clamp01(brake);
            Steer = Mathf.Clamp(steer, -1f, 1f);
            Handbrake = handbrake;
            Boost = boost;
            ResetPressed = reset;
        }

        public static void Clear()
        {
            Throttle = 0f;
            Brake = 0f;
            Steer = 0f;
            Handbrake = false;
            Boost = false;
            ResetPressed = false;
        }
    }
}
