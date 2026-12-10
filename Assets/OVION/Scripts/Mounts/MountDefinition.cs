using UnityEngine;

namespace Ovion
{
    public enum MountBody { Horse, Wolf, Griffin, Dragon }

    /// <summary>Data-driven mount definition.</summary>
    [CreateAssetMenu(menuName = "OVION/Mount Definition", fileName = "Mount_")]
    public sealed class MountDefinition : ScriptableObject
    {
        public string id = "mount";
        public string displayName = "Horse";
        public MountBody body = MountBody.Horse;
        public float walkSpeed = 7f;
        public float sprintSpeed = 14f;
        public float jumpHeight = 1.8f;
        public bool canFly;
        public float flySpeed = 12f;
        public Color primaryColor = new Color(0.6f, 0.4f, 0.25f);
        public Color secondaryColor = new Color(0.35f, 0.22f, 0.12f);
        [Tooltip("Item ID needed to tame this mount. Empty = tamed from start.")]
        public string tameItemId = "";
        public float scale = 1f;
    }
}
