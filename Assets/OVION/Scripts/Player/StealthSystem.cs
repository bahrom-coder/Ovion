using UnityEngine;

namespace Ovion
{
    /// <summary>Yashirin harakatlanish va orqadan hujum tizimi.</summary>
    public sealed class StealthSystem : MonoBehaviour
    {
        public bool  IsSneaking   { get; private set; }
        public float DetectRadius { get; private set; } = 10f;

        public float BackstabMultiplier = 3.0f;
        public float SneakSpeedMult     = 0.55f;

        private PlayerCharacter _player;
        private Renderer[]      _renderers;
        private float           _stealthLevel; // 0=visible 1=invisible

        private void Awake()
        {
            _player    = GetComponent<PlayerCharacter>();
            _renderers = GetComponentsInChildren<Renderer>();
        }

        private void Update()
        {
            bool wantSneak = InputReader.Held(GameAction.Crouch);
            IsSneaking = wantSneak;

            float targetStealth = IsSneaking ? 1f : 0f;
            _stealthLevel = Mathf.MoveTowards(_stealthLevel, targetStealth, Time.deltaTime * 2f);

            // Reduce detection radius when sneaking
            DetectRadius = Mathf.Lerp(10f, 3f, _stealthLevel);

            // Slight transparency effect
            foreach (var r in _renderers)
                if (r != null)
                    SetAlpha(r, Mathf.Lerp(1f, 0.4f, _stealthLevel * 0.6f));

            if (IsSneaking && Time.frameCount % 60 == 0)
                GameEvents.Notify("Sneaking...", new Color(0.5f, 0.8f, 0.5f));
        }

        /// <summary>Call from melee attack code. Returns backstab damage if applicable.</summary>
        public float GetMeleeDamageBonus(Transform target)
        {
            if (!IsSneaking) return 1f;
            float angle = Vector3.Angle(target.forward, transform.position - target.position);
            bool behind = angle < 60f;
            if (behind)
            {
                GameEvents.Notify("Backstab!", new Color(1f, 0.3f, 0.9f));
                VfxSystem.Burst(target.position + Vector3.up, new Color(1f, 0.1f, 0.8f), 15, 2f, 0.1f);
                IsSneaking = false;
                return BackstabMultiplier;
            }
            return 1f;
        }

        private void SetAlpha(Renderer r, float a)
        {
            foreach (var m in r.materials)
            {
                var c = m.color; c.a = a; m.color = c;
                m.SetFloat("_Surface", a < 1f ? 1f : 0f);
            }
        }
    }
}
