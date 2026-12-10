using UnityEngine;
using System.Collections;

namespace Ovion
{
    /// <summary>Karavotda yotish — tunni tez o'tkazish + HP regeneratsiya.</summary>
    public sealed class Bed : MonoBehaviour, IInteractable
    {
        public bool Occupied { get; private set; }

        public string GetPrompt(IInteractor i) =>
            Occupied ? "Bed (Occupied)" : "[E] Sleep (skip to morning)";

        public void Interact(IInteractor i)
        {
            if (Occupied) return;
            var pc = (i as Component)?.GetComponent<PlayerCharacter>();
            if (pc == null) return;

            var day = DayNightCycle.Instance;
            if (day == null) return;

            if (!day.IsNight)
            {
                GameEvents.Notify("Can only sleep at night.", GameEvents.WarnColor);
                return;
            }

            StartCoroutine(SleepCoroutine(pc));
        }

        private IEnumerator SleepCoroutine(PlayerCharacter pc)
        {
            Occupied = true;
            GameEvents.Notify("Sleeping... (skip to morning)", new Color(0.5f, 0.5f, 0.8f));

            // Fade effect would go here — just fast-forward time
            float elapsed = 0f;
            float duration = 2f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                // Fast-forward time to 6am
                if (DayNightCycle.Instance != null)
                {
                    float target = 6f;
                    var clock = DayNightCycle.Instance;
                    if (Mathf.Abs(clock.TimeOfDay - target) > 0.05f)
                        clock.TimeOfDay = Mathf.MoveTowards(clock.TimeOfDay, target, 2f * Time.deltaTime);
                }
                yield return null;
            }

            // Heal player fully
            var vitals = pc.Vitals?.Stats;
            if (vitals != null)
            {
                vitals.Health.Add(vitals.Health.Max);
                vitals.Stamina.Add(vitals.Stamina.Max);
            }

            if (DayNightCycle.Instance != null)
                DayNightCycle.Instance.TimeOfDay = 6f;

            Occupied = false;
            GameEvents.Notify("Rested! HP and Stamina fully restored.", GameEvents.GoodColor);
            AchievementSystem.Track("first_sleep");
        }

        public static Bed CreateAt(Vector3 pos, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Bed";
            go.transform.SetParent(parent);
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(1.2f, 0.4f, 2.2f);
            go.GetComponent<Renderer>().material.color = new Color(0.6f, 0.4f, 0.4f);

            // Pillow
            var pillow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillow.transform.SetParent(go.transform);
            pillow.transform.localPosition = new Vector3(0, 0.6f, 0.4f);
            pillow.transform.localScale    = new Vector3(0.8f, 0.3f, 0.4f);
            pillow.GetComponent<Renderer>().material.color = Color.white;
            Destroy(pillow.GetComponent<Collider>());

            return go.AddComponent<Bed>();
        }
    }
}
