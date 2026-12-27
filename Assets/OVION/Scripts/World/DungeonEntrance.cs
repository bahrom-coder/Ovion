using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Trigger placed in the world that launches the DungeonGenerator when the player walks in.
    /// Place a large trigger collider on the same GameObject.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class DungeonEntrance : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool _teleportPlayer = true;

        private bool _generating;

        private void Awake()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        // IInteractable ----------------------------------------------------------------
        public string GetPrompt(IInteractor interactor) => "[E] Enter Dungeon";

        public void Interact(IInteractor interactor)
        {
            if (_generating) return;
            Enter(interactor.Root);
        }

        // Also support walk-in trigger
        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (_generating) return;
            Enter(other.gameObject.transform);
        }

        private void Enter(Transform playerRoot)
        {
            _generating = true;
            var session = GameSession.Instance;
            if (session == null) { _generating = false; return; }

            var genGo = new GameObject("DungeonInstance");
            genGo.transform.SetParent(session.transform, false);
            var gen = genGo.AddComponent<DungeonGenerator>();
            gen.Generate(transform.position, session.World, ContentDatabase.Active);

            if (_teleportPlayer && playerRoot != null)
                playerRoot.position = transform.position + new Vector3(0, gen.firstDepth + 1.5f, 0);

            _generating = false;
        }
    }
}
