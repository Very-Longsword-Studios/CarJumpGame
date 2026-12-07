using UnityEngine;

namespace StuntGame
{
    /// <summary>
    /// Visual progress marker for the blockout course. When the player car passes
    /// through the trigger, every assigned renderer switches to the active colour.
    /// No text or HUD is involved - the level itself gives the feedback.
    /// </summary>
    public class CheckpointGate : MonoBehaviour
    {
        public Renderer[] parts;
        public Color idleColor = new Color(1f, 0.45f, 0.2f);
        public Color activeColor = new Color(0.25f, 1f, 0.45f);

        bool triggered;
        MaterialPropertyBlock block;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            Paint(idleColor);
        }

        void OnTriggerEnter(Collider other)
        {
            if (triggered) return;
            if (other.GetComponentInParent<ArcadeCarController>() == null) return;

            triggered = true;
            Paint(activeColor);

            Collider trigger = GetComponent<Collider>();
            if (trigger != null) trigger.enabled = false;
        }

        void Paint(Color color)
        {
            if (parts == null) return;
            foreach (Renderer part in parts)
            {
                if (part == null) continue;
                part.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                part.SetPropertyBlock(block);
            }
        }
    }
}
