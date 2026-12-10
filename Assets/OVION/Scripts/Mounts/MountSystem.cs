using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Mount system: taming wild mounts found in the world, riding, dismounting.
    /// While mounted the PlayerController is disabled; MountSystem drives movement instead.
    /// Press Mount (H) near a wild mount to tame/mount; press H again to dismount.
    /// </summary>
    public sealed class MountSystem : MonoBehaviour
    {
        public static MountSystem Instance { get; private set; }

        public bool IsMounted { get; private set; }
        public MountDefinition ActiveMount { get; private set; }
        public GameObject MountObject { get; private set; }

        private PlayerCharacter _player;
        private CharacterController _cc;
        private Vector3 _velocity;
        private float _vertY;
        // Available (tamed) mounts
        private readonly List<MountDefinition> _tamedMounts = new List<MountDefinition>();
        private int _selectedMount;

        private const float MountRadius = 5f;
        private const float Gravity = -22f;

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void Initialize(PlayerCharacter player)
        {
            _player = player;
            _cc = player.GetComponent<CharacterController>();
        }

        public void AddTamedMount(MountDefinition def)
        {
            if (!_tamedMounts.Contains(def))
            {
                _tamedMounts.Add(def);
                GameEvents.Notify($"You have tamed a {def.displayName}!", GameEvents.GoodColor);
            }
        }

        private void Update()
        {
            if (_player == null) return;

            if (InputReader.Pressed(GameAction.Mount))
            {
                if (IsMounted) Dismount();
                else TryMount();
            }

            if (IsMounted) UpdateMountMovement(Time.deltaTime);
        }

        private void TryMount()
        {
            if (_tamedMounts.Count == 0)
            {
                GameEvents.Notify("You have no tamed mount. Find and tame one first.", GameEvents.WarnColor);
                return;
            }
            var def = _tamedMounts[_selectedMount % _tamedMounts.Count];
            Mount(def);
        }

        private void Mount(MountDefinition def)
        {
            ActiveMount = def;
            IsMounted = true;
            _player.Controller.MovementLocked = true;
            _player.Controller.enabled = false;

            MountObject = BuildMountVisual(def);
            MountObject.transform.position = _player.transform.position;
            _player.transform.SetParent(MountObject.transform, true);
            _player.transform.localPosition = new Vector3(0f, 1.1f * def.scale, 0f);

            _velocity = Vector3.zero;
            _vertY = 0f;

            GameEvents.RaiseMountRidden(def.id);
            GameEvents.Notify($"Mounted: {def.displayName}. Press H to dismount.", GameEvents.InfoColor);
            AudioService.Play("footstep", _player.transform.position, 0.6f, 0.7f);
        }

        private void Dismount()
        {
            if (!IsMounted) return;
            _player.transform.SetParent(null, true);
            _player.Controller.enabled = true;
            _player.Controller.MovementLocked = false;

            if (MountObject != null) Destroy(MountObject);
            MountObject = null;
            IsMounted = false;
            ActiveMount = null;

            GameEvents.RaiseMountDismounted();
            GameEvents.Notify("Dismounted.", GameEvents.InfoColor);
        }

        private void UpdateMountMovement(float dt)
        {
            if (ActiveMount == null || MountObject == null) return;
            var def = ActiveMount;

            float yaw = _player.Controller.CameraRig != null ? _player.Controller.CameraRig.Yaw : MountObject.transform.eulerAngles.y;
            Vector2 input = InputReader.Move;
            Quaternion yawRot = Quaternion.Euler(0, yaw, 0);
            Vector3 wish = yawRot * new Vector3(input.x, 0, input.y);
            if (wish.sqrMagnitude > 1) wish.Normalize();

            bool sprint = InputReader.Held(GameAction.Sprint);
            float speed = sprint ? def.sprintSpeed : def.walkSpeed;

            Vector3 horiz = new Vector3(_velocity.x, 0, _velocity.z);
            horiz = Vector3.MoveTowards(horiz, wish * speed, 20f * dt);
            _velocity.x = horiz.x;
            _velocity.z = horiz.z;

            if (def.canFly)
            {
                if (InputReader.Held(GameAction.Jump)) _vertY = def.flySpeed;
                else if (InputReader.Held(GameAction.Crouch)) _vertY = -def.flySpeed;
                else _vertY = Mathf.MoveTowards(_vertY, 0, 10f * dt);
                _velocity.y = _vertY;
            }
            else
            {
                bool grounded = IsGrounded();
                if (grounded && _velocity.y < 0) _velocity.y = -2f;
                if (grounded && InputReader.Pressed(GameAction.Jump))
                    _velocity.y = Mathf.Sqrt(def.jumpHeight * -2f * Gravity);
                _velocity.y += Gravity * dt;
            }

            if (!MathUtil.IsFinite(_velocity)) _velocity = Vector3.zero;
            MountObject.transform.position += _velocity * dt;

            if (wish.sqrMagnitude > 0.01f)
                MountObject.transform.rotation = Quaternion.RotateTowards(
                    MountObject.transform.rotation, Quaternion.LookRotation(wish.normalized), 540f * dt);

            SnapToGround();
        }

        private bool IsGrounded()
        {
            return Physics.CheckSphere(MountObject.transform.position + Vector3.down * 0.1f, 0.4f, Layers.GroundMask, QueryTriggerInteraction.Ignore);
        }

        private void SnapToGround()
        {
            if (ActiveMount == null || ActiveMount.canFly || _velocity.y > 0.1f) return;
            Vector3 p = MountObject.transform.position;
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 4f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                float ground = hit.point.y;
                if (p.y < ground + 0.3f)
                {
                    MountObject.transform.position = new Vector3(p.x, ground, p.z);
                    _velocity.y = Mathf.Max(_velocity.y, 0f);
                }
            }
        }

        private static GameObject BuildMountVisual(MountDefinition def)
        {
            var go = new GameObject("Mount_" + def.id);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0, 0.6f * def.scale, 0);
            body.transform.localScale = new Vector3(0.65f * def.scale, 0.5f * def.scale, 1.1f * def.scale);
            body.transform.localEulerAngles = new Vector3(90, 0, 0);
            Destroy(body.GetComponent<CapsuleCollider>());
            var mr = body.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mr.sharedMaterial.color = def.primaryColor;
            }
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.4f * def.scale; col.radius = 0.5f * def.scale;
            col.center = new Vector3(0, 0.7f * def.scale, 0); col.direction = 2;
            return go;
        }
    }
}
