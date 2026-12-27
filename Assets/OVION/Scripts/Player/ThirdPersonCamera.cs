using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Player camera with two modes: first person (the default — the view from the hero's own eyes)
    /// and an orbiting over-the-shoulder third person with zoom and collision. V toggles between them;
    /// scrolling all the way in enters first person and scrolling out leaves it.
    /// Also provides the aim ray used by interaction, combat and spells.
    /// </summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target { get; set; }
        public Camera Cam { get; private set; }
        private float _yaw;
        private float _pitch = 12f;

        /// <summary>Camera yaw in degrees. Non-finite values are rejected (a NaN here would spread to the player).</summary>
        public float Yaw
        {
            get => _yaw;
            set { if (!float.IsNaN(value) && !float.IsInfinity(value)) _yaw = Mathf.Repeat(value, 360f); }
        }

        /// <summary>Camera pitch in degrees. Non-finite values (e.g. from a corrupted save) fall back to the default.</summary>
        public float Pitch
        {
            get => _pitch;
            set => _pitch = float.IsNaN(value) || float.IsInfinity(value) ? 12f : value;
        }
        public float Distance { get; private set; } = 5f;

        public float minDistance = 1.8f;
        public float maxDistance = 9f;
        public float minPitch = -40f;
        public float maxPitch = 75f;
        public Vector3 pivotOffset = new Vector3(0f, 1.65f, 0f);
        public float shoulderOffset = 0.55f;
        public float baseSensitivity = 0.12f;

        [Header("First person")]
        /// <summary>Eye height as a fraction of the character controller height (follows crouching).</summary>
        public float eyeHeightFactor = 0.92f;
        public float eyeForwardOffset = 0.12f;
        public float firstPersonMinPitch = -85f;
        public float firstPersonMaxPitch = 85f;

        private bool _firstPerson = false;
        private int _thirdPersonCullingMask = ~0;
        private CharacterController _targetCC;
        private WorldGenerator _cachedGen;

        /// <summary>True while the camera looks out of the hero's eyes. The hero's own body is hidden from the camera.</summary>
        public bool FirstPerson
        {
            get => _firstPerson;
            set
            {
                _firstPerson = value;
                ApplyCullingMask();
            }
        }

        public void ToggleView() => FirstPerson = !_firstPerson;

        private void ApplyCullingMask()
        {
            if (Cam == null) return;
            // Hide the hero's own mesh in first person so the camera never sees the inside of the head.
            Cam.cullingMask = _firstPerson ? _thirdPersonCullingMask & ~(1 << Layers.Player) : _thirdPersonCullingMask;
        }

        private float _sensitivity = 1f;
        private bool _invertY;
        private float _currentDistance = 5f;
        private Vector3 _smoothPivot;
        private float _shake;

        public static ThirdPersonCamera Create(Camera cam)
        {
            var rig = cam.gameObject.GetComponent<ThirdPersonCamera>();
            if (rig == null) rig = cam.gameObject.AddComponent<ThirdPersonCamera>();
            rig.Cam = cam;
            rig._thirdPersonCullingMask = cam.cullingMask;
            rig.ApplyCullingMask();
            return rig;
        }

        private void Awake()
        {
            if (Cam == null) Cam = GetComponent<Camera>();
            if (Cam != null) _thirdPersonCullingMask = Cam.cullingMask;
            GameSettings.Changed += Apply;
        }

        private void OnDestroy() => GameSettings.Changed -= Apply;

        private float _minFarClip;

        /// <summary>Lower bound for the far clip plane (set from the world's terrain view distance).</summary>
        public float MinFarClip
        {
            get => _minFarClip;
            set
            {
                _minFarClip = value;
                if (Cam != null) Cam.farClipPlane = Mathf.Max(Cam.farClipPlane, value);
            }
        }

        public void Apply(GameSettings s)
        {
            if (s == null) return;
            _sensitivity = s.mouseSensitivity;
            _invertY = s.invertY;
            if (Cam != null) Cam.fieldOfView = s.fieldOfView;
            if (Cam != null) Cam.farClipPlane = Mathf.Max(350f, (s.viewDistanceChunks + 1) * 64f * 1.5f, _minFarClip);
        }

        public void SnapBehindTarget()
        {
            if (Target == null) return;
            Yaw = Target.eulerAngles.y;
            _smoothPivot = Vector3.zero;
            LateUpdate();
        }

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        private void LateUpdate()
        {
            if (Target == null) return;
            if (InputReader.Pressed(GameAction.ToggleView)) ToggleView();
            Vector2 look = InputReader.Look;
            Yaw += look.x * baseSensitivity * _sensitivity;
            Pitch += (_invertY ? look.y : -look.y) * baseSensitivity * _sensitivity;
            float zoom = InputReader.Zoom;
            if (_firstPerson)
            {
                // Scrolling out steps back into third person.
                if (zoom < -0.01f)
                {
                    FirstPerson = false;
                    Distance = minDistance;
                    _currentDistance = minDistance;
                }
            }
            else if (zoom > 0.01f && Distance <= minDistance + 0.01f) FirstPerson = true; // scrolled all the way in
            else if (Mathf.Abs(zoom) > 0.01f) Distance = Mathf.Clamp(Distance - zoom * 0.8f, minDistance, maxDistance);

            if (_firstPerson)
            {
                Pitch = Mathf.Clamp(Pitch, firstPersonMinPitch, firstPersonMaxPitch);
                UpdateFirstPerson();
                return;
            }
            Pitch = Mathf.Clamp(Pitch, minPitch, maxPitch);

            Vector3 targetPivot = Target.position + pivotOffset;
            _smoothPivot = Vector3.Lerp(_smoothPivot == Vector3.zero ? targetPivot : _smoothPivot, targetPivot, 1f - Mathf.Exp(-18f * Time.deltaTime));
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 right = rot * Vector3.right;
            Vector3 pivot = _smoothPivot + right * shoulderOffset * Mathf.InverseLerp(minDistance * 0.5f, maxDistance, Distance + 2f);

            // Pull the camera in when geometry blocks the view.
            float wanted = Distance;
            if (Physics.SphereCast(pivot, 0.25f, -(rot * Vector3.forward), out var hit, Distance, Layers.CameraCollisionMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(0.6f, hit.distance - 0.1f);
            _currentDistance = wanted < _currentDistance ? wanted : Mathf.Lerp(_currentDistance, wanted, 1f - Mathf.Exp(-6f * Time.deltaTime));

            Vector3 pos = pivot - rot * Vector3.forward * _currentDistance;
            // Never dip under the water/terrain surface awkwardly.
            if (_cachedGen == null) Services.TryGet(out _cachedGen);
            if (_cachedGen != null)
            {
                float ground = _cachedGen.GetHeight(pos.x, pos.z) + 0.4f;
                if (pos.y < ground) pos.y = ground;
            }
            if (_shake > 0f)
            {
                pos += Random.insideUnitSphere * _shake * 0.15f;
                _shake = Mathf.Max(0f, _shake - Time.deltaTime * 3f);
            }
            transform.SetPositionAndRotation(pos, rot);
        }

        public void SetTarget(Transform t)
        {
            Target = t;
            _targetCC = t != null ? t.GetComponent<CharacterController>() : null;
        }

        private void UpdateFirstPerson()
        {
            float height = 1.8f;
            if (_targetCC != null) height = _targetCC.height;
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Quaternion yawRot = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 eye = Target.position + Vector3.up * (height * eyeHeightFactor) + yawRot * Vector3.forward * eyeForwardOffset;
            // Smooth only the vertical motion (steps, crouching); horizontal follows exactly to avoid lag.
            float y = _smoothPivot == Vector3.zero ? eye.y : Mathf.Lerp(_smoothPivot.y, eye.y, 1f - Mathf.Exp(-20f * Time.deltaTime));
            eye.y = y;
            _smoothPivot = eye;
            _currentDistance = 0f;
            if (_shake > 0f)
            {
                eye += Random.insideUnitSphere * _shake * 0.05f;
                _shake = Mathf.Max(0f, _shake - Time.deltaTime * 3f);
            }
            transform.SetPositionAndRotation(eye, rot);
        }

        /// <summary>Ray through the screen centre (the crosshair).</summary>
        public Ray AimRay => new Ray(transform.position, transform.forward);

        /// <summary>World point the crosshair is aiming at, up to maxDistance.</summary>
        public Vector3 AimPoint(float maxDist, int mask)
        {
            var ray = AimRay;
            if (Physics.Raycast(ray, out var hit, maxDist + _currentDistance, mask, QueryTriggerInteraction.Ignore)) return hit.point;
            return ray.origin + ray.direction * (maxDist + _currentDistance);
        }

        public float CurrentDistance => _currentDistance;

        /// <summary>Sets orbit distance directly (e.g. close-up framing checks) outside first-person lock.</summary>
        public void SetDistance(float dist)
        {
            if (float.IsNaN(dist) || float.IsInfinity(dist)) return;
            Distance = Mathf.Clamp(dist, 0.9f, maxDistance);
            _currentDistance = Distance;
            if (Target != null && !_firstPerson) LateUpdate();
        }
    }
}
