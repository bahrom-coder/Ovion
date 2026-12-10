using UnityEngine;

namespace Ovion
{
    /// <summary>Qayiq — suv yuzasida harakatlanish.</summary>
    public sealed class Boat : MonoBehaviour, IInteractable
    {
        public float MoveSpeed = 5f;
        public float TurnSpeed = 90f;

        private bool  _occupied;
        private PlayerCharacter _rider;
        private float _seaY;

        private void Start()
        {
            var gen = GameSession.Instance?.World;
            _seaY = gen != null ? gen.SeaLevel : 0f;
            transform.position = new Vector3(transform.position.x, _seaY + 0.3f, transform.position.z);
        }

        private void Update()
        {
            // Stay on water surface
            var pos = transform.position;
            pos.y = _seaY + 0.3f + Mathf.Sin(Time.time * 0.8f) * 0.1f;
            transform.position = pos;

            if (!_occupied || _rider == null) return;

            Vector2 input = InputReader.Move;
            if (input.sqrMagnitude > 0.01f)
            {
                transform.Rotate(0f, input.x * TurnSpeed * Time.deltaTime, 0f);
                transform.position += transform.forward * input.y * MoveSpeed * Time.deltaTime;
            }

            // Keep player on boat
            _rider.transform.position = transform.position + Vector3.up * 1f;
            _rider.transform.rotation = transform.rotation;

            // Exit boat
            if (InputReader.Pressed(GameAction.Interact))
                Exit();
        }

        public string GetPrompt(IInteractor i) => _occupied ? "[E] Exit boat" : "[E] Board boat";

        public void Interact(IInteractor i)
        {
            if (_occupied) { Exit(); return; }
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;
            _occupied = true;
            _rider    = pc;
            GameEvents.Notify("Sailing! Use WASD to steer.", GameEvents.InfoColor);
        }

        private void Exit()
        {
            if (_rider != null)
                _rider.transform.position = transform.position + transform.right * 2f + Vector3.up;
            _rider    = null;
            _occupied = false;
            GameEvents.Notify("Disembarked.", GameEvents.InfoColor);
        }

        public static Boat CreateAt(Vector3 pos)
        {
            var hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hull.name = "Boat";
            hull.transform.position   = pos;
            hull.transform.localScale = new Vector3(1.8f, 0.5f, 4f);
            hull.GetComponent<Renderer>().material.color = new Color(0.5f, 0.3f, 0.15f);
            return hull.AddComponent<Boat>();
        }
    }
}
