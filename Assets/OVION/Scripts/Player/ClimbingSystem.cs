using UnityEngine;

namespace Ovion
{
    /// <summary>Optional marker component for custom climbable objects regardless of slope angle.</summary>
    public sealed class ClimbableSurface : MonoBehaviour { }

    /// <summary>
    /// Wall and steep-cliff climbing helper used by <see cref="PlayerController"/>'s ClimbMoveState.
    /// Uses CharacterController raycasts (no Rigidbody or predefined Unity Tag required).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ClimbingSystem : MonoBehaviour
    {
        public static ClimbingSystem Instance { get; private set; }

        public float climbSpeed = 3.0f;
        public float detectionDistance = 0.75f;
        public float minWallSlopeAngle = 60f;

        public bool IsClimbing { get; private set; }

        private CharacterController _cc;

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal void SetClimbingState(bool climbing) => IsClimbing = climbing;

        public void StopClimbing()
        {
            IsClimbing = false;
        }

        /// <summary>Detects a climbable wall or steep rock/building face ahead of the player.</summary>
        public bool TryDetectClimbSurface(out Vector3 surfaceNormal)
        {
            surfaceNormal = -transform.forward;
            Vector3 origin = transform.position + Vector3.up * 0.85f;
            int mask = Layers.GroundMask | (1 << Layers.Resource);
            if (Physics.Raycast(origin, transform.forward, out var hit, detectionDistance, mask, QueryTriggerInteraction.Ignore))
            {
                if (Vector3.Angle(hit.normal, Vector3.up) > minWallSlopeAngle || hit.collider.GetComponentInParent<ClimbableSurface>() != null)
                {
                    surfaceNormal = hit.normal;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Returns a mantle step when the player reaches the top of a climbable ledge.</summary>
        public bool CanMantleTop(out Vector3 mantleDelta)
        {
            mantleDelta = Vector3.zero;
            float height = _cc != null ? _cc.height : 1.8f;
            Vector3 top = transform.position + Vector3.up * (height + 0.15f);
            Vector3 forwardStep = transform.forward * 0.65f;
            int mask = Layers.GroundMask | (1 << Layers.Resource);
            if (Physics.CheckSphere(top + forwardStep, 0.28f, mask, QueryTriggerInteraction.Ignore))
                return false;

            if (Physics.Raycast(top + forwardStep, Vector3.down, out var downHit, 1.4f, mask, QueryTriggerInteraction.Ignore))
            {
                mantleDelta = (downHit.point + Vector3.up * 0.08f) - transform.position;
                return true;
            }
            return false;
        }
    }
}
