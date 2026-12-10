using UnityEngine;

namespace Ovion
{
    /// <summary>Qoya/devor tirmashish — WASD bilan tirmashadi, Space bilan sakraydi.</summary>
    public sealed class ClimbingSystem : MonoBehaviour
    {
        public static ClimbingSystem Instance { get; private set; }

        public bool IsClimbing { get; private set; }

        private CharacterController _cc;
        private float _climbSpeed = 3f;

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
        }

        private void Update()
        {
            // Suvda tirmashish o'chiq
            if (SwimmingSystem.Instance != null && SwimmingSystem.Instance.IsSwimming)
            {
                if (IsClimbing) StopClimbing();
                return;
            }

            if (IsClimbing)
            {
                HandleClimbing();
                // Devor tekshirish — narsa yo'q bo'lsa tushish
                if (!ClimbableAhead()) StopClimbing();
            }
            else
            {
                TryStartClimbing();
            }
        }

        private void TryStartClimbing()
        {
            // Suzayotganda yoki suvda bo'lganda tirmashishni boshlama
            var swim = GetComponent<PlayerController>();
            if (swim != null && swim.IsSwimming) return;
            if (SwimmingSystem.Instance != null && SwimmingSystem.Instance.IsSwimming) return;

            if (!InputReader.Pressed(GameAction.Jump)) return;
            if (ClimbableAhead()) StartClimbing();
        }

        private bool ClimbableAhead()
        {
            Ray ray = new Ray(transform.position + Vector3.up * 0.5f, transform.forward);
            if (Physics.Raycast(ray, out var hit, 0.6f))
            {
                // "Climbable" tag bo'lsa yoki qiyalik 60°dan past bo'lsa
                return hit.collider.CompareTag("Climbable") ||
                       Vector3.Angle(hit.normal, Vector3.up) > 60f;
            }
            return false;
        }

        private void StartClimbing()
        {
            IsClimbing = true;
            var rb = GetComponent<Rigidbody>();
            if (rb != null) rb.useGravity = false;
        }

        public void StopClimbing()
        {
            IsClimbing = false;
            var rb = GetComponent<Rigidbody>();
            if (rb != null) rb.useGravity = true;
        }

        private void HandleClimbing()
        {
            float v = InputReader.Held(GameAction.Jump)   ? 1f :
                      InputReader.Held(GameAction.Crouch)  ? -1f : 0f;

            Vector3 move = transform.up * v;
            if (_cc != null) _cc.Move(move * _climbSpeed * Time.deltaTime);
            else transform.position += move * _climbSpeed * Time.deltaTime;

            // Sakrash — devordan uloqtirish
            if (InputReader.Pressed(GameAction.Sprint))
            {
                StopClimbing();
                var rb = GetComponent<Rigidbody>();
                if (rb != null) rb.AddForce((-transform.forward + Vector3.up) * 6f, ForceMode.Impulse);
            }
        }
    }
}
