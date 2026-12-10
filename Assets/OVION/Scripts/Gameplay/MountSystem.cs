using UnityEngine;

namespace Ovion
{
    /// <summary>Ot minish tizimi. [H] tugmasi bilan minish/tushish.</summary>
    public sealed class PlayerMountSystem : MonoBehaviour
    {
        public static PlayerMountSystem Instance { get; private set; }

        public bool    IsMounted   { get; private set; }
        public float   MountSpeed  = 12f;

        private PlayerCharacter _player;
        private GameObject      _mountObj;
        private Mount           _currentMount;

        private void Awake() { Instance = this; _player = GetComponent<PlayerCharacter>(); }


        private void Update()
        {
            if (!InputReader.Pressed(GameAction.Mount)) return;

            if (IsMounted) Dismount();
            else TryMount();
        }

        private void TryMount()
        {
            var cols = Physics.OverlapSphere(transform.position, 3f);
            foreach (var c in cols)
            {
                var m = c.GetComponent<Mount>();
                if (m != null && !m.IsOccupied)
                {
                    DoMount(m);
                    return;
                }
            }
            GameEvents.Notify("No mount nearby.", GameEvents.InfoColor);
        }

        private void DoMount(Mount m)
        {
            _currentMount = m;
            m.IsOccupied  = true;
            IsMounted     = true;
            _player.transform.SetParent(m.transform);
            _player.transform.localPosition = new Vector3(0, 1.2f, 0);
            GameEvents.Notify($"Mounted {m.MountName}!", new Color(0.9f, 0.75f, 0.3f));
        }

        private void Dismount()
        {
            if (_currentMount != null) _currentMount.IsOccupied = false;
            _player.transform.SetParent(null);
            IsMounted = false;
            GameEvents.Notify("Dismounted.", GameEvents.InfoColor);
        }

        public float GetSpeedMultiplier() => IsMounted ? MountSpeed / 5f : 1f;
    }

    /// <summary>Ot obyekti. Dunyoga joylashtiriladi.</summary>
    public sealed class Mount : MonoBehaviour
    {
        public string MountName  = "Horse";
        public bool   IsOccupied = false;
        public float  WalkSpeed  = 10f;

        private void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null) r.material.color = new Color(0.55f, 0.35f, 0.2f);
        }

        private void Update()
        {
            if (!IsOccupied) return;
            // Mount moves with player input
            Vector2 move = InputReader.Move;
            if (move.sqrMagnitude > 0.01f)
            {
                var dir = new Vector3(move.x, 0, move.y);
                transform.position += dir * WalkSpeed * Time.deltaTime;
                transform.forward   = Vector3.Lerp(transform.forward, dir, Time.deltaTime * 8f);
            }
        }

        public static Mount CreateAt(Vector3 pos, string name = "Horse")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(0.8f, 1f, 1.6f);
            var m = go.AddComponent<Mount>();
            m.MountName = name;
            return m;
        }
    }
}
