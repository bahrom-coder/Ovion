using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Stealth detection scaling and backstab multiplier while crouching.
    /// Avoids per-frame material instancing to keep Intel Iris Xe frame times clean.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StealthSystem : MonoBehaviour
    {
        public bool IsSneaking { get; private set; }
        public float DetectRadius { get; private set; } = 10f;

        public float BackstabMultiplier = 3.0f;
        public float SneakSpeedMult = 0.55f;

        private PlayerController _controller;
        private float _stealthLevel;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
        }

        private void Update()
        {
            IsSneaking = _controller != null
                ? _controller.IsCrouching
                : InputReader.Held(GameAction.Crouch);

            float targetStealth = IsSneaking ? 1f : 0f;
            _stealthLevel = Mathf.MoveTowards(_stealthLevel, targetStealth, Time.deltaTime * 2f);
            DetectRadius = Mathf.Lerp(10f, 3f, _stealthLevel);
        }

        /// <summary>Returns backstab damage multiplier when striking an enemy from behind while sneaking.</summary>
        public float GetMeleeDamageBonus(Transform target)
        {
            if (!IsSneaking || target == null) return 1f;
            Vector3 toAttacker = transform.position - target.position;
            toAttacker.y = 0f;
            Vector3 targetFwd = target.forward;
            targetFwd.y = 0f;
            if (toAttacker.sqrMagnitude < 0.001f || targetFwd.sqrMagnitude < 0.001f) return 1f;

            float angle = Vector3.Angle(-targetFwd, toAttacker);
            if (angle < 60f)
            {
                GameEvents.Notify("Backstab!", new Color(1f, 0.3f, 0.9f));
                VfxSystem.Burst(target.position + Vector3.up, new Color(1f, 0.1f, 0.8f), 15, 2f, 0.1f);
                return BackstabMultiplier;
            }
            return 1f;
        }
    }
}
