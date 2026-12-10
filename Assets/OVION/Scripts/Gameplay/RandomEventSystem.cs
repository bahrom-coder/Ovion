using UnityEngine;
using System.Collections;

namespace Ovion
{
    public enum WorldEventType { GoblinRaid, MeteorShower, TreasureChest, BloodMoon, Earthquake }

    /// <summary>Har 10-25 daqiqada tasodifiy dunyo hodisasi.</summary>
    public sealed class RandomEventSystem : MonoBehaviour
    {
        public static RandomEventSystem Instance { get; private set; }

        private float _nextEventTime;

        private void Awake()
        {
            Instance = this;
            ScheduleNext();
        }

        private void Update()
        {
            if (Time.time >= _nextEventTime)
            {
                TriggerRandom();
                ScheduleNext();
            }
        }

        private void ScheduleNext() =>
            _nextEventTime = Time.time + Random.Range(600f, 1500f);

        public static void TriggerRandom()
        {
            // 20% chance to spawn wandering trader instead
            if (Random.value < 0.2f)
            {
                var player = GameSession.Instance?.Player;
                if (player != null) WanderingTrader.SpawnNear(player.transform.position);
                return;
            }
            var e = (WorldEventType)Random.Range(0, 5);
            Trigger(e);
        }

        public static void Trigger(WorldEventType e)
        {
            switch (e)
            {
                case WorldEventType.GoblinRaid:    StartGoblinRaid();     break;
                case WorldEventType.MeteorShower:  StartMeteorShower();   break;
                case WorldEventType.TreasureChest: SpawnTreasureChest();  break;
                case WorldEventType.BloodMoon:     ActivateBloodMoon();   break;
                case WorldEventType.Earthquake:    TriggerEarthquake();   break;
            }
        }

        // --- Goblin Raid ---
        private static void StartGoblinRaid()
        {
            GameEvents.Notify("⚔ GOBLIN RAID! Goblins are attacking nearby!", new Color(1f, 0.5f, 0.2f));
            var player = GameSession.Instance?.Player;
            if (player == null) return;
            for (int i = 0; i < 6; i++)
            {
                var offset = Random.insideUnitSphere * 20f;
                offset.y = 0;
                var pos = player.transform.position + offset;
                WorldBoss.CreateAt(pos, "Goblin_Raider");
            }
        }

        // --- Meteor Shower ---
        private static void StartMeteorShower()
        {
            GameEvents.Notify("☄ METEOR SHOWER! Strange rocks fall from the sky!", new Color(1f, 0.8f, 0.3f));
            var player = GameSession.Instance?.Player;
            if (player == null) return;
            Instance?.StartCoroutine(MeteorCoroutine(player.transform.position));
        }

        private static IEnumerator MeteorCoroutine(Vector3 center)
        {
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSeconds(Random.Range(0.5f, 2f));
                var pos = center + new Vector3(Random.Range(-30f, 30f), 0, Random.Range(-30f, 30f));
                VfxSystem.Burst(pos + Vector3.up * 15f, new Color(1f, 0.4f, 0.1f), 20, 8f, 0.2f);
                yield return new WaitForSeconds(1.5f);

                // Zarar AOE
                VfxSystem.Burst(pos, new Color(1f, 0.6f, 0.1f), 30, 5f, 0.15f);
                AudioService.Play("explosion", pos, 1.2f, 0.9f);
                var hits = Physics.OverlapSphere(pos, 4f);
                foreach (var h in hits)
                {
                    var dmg = h.GetComponentInParent<IDamageable>();
                    if (dmg == null) continue;
                    var info = new DamageInfo { amount = 40f, type = DamageType.Fire, point = pos, direction = Vector3.down, sourceTeam = Team.Neutral };
                    dmg.TakeDamage(in info);
                }

                // star_ore yoki iron_ore tushishi
                if (Random.value < 0.4f)
                {
                    var go = new GameObject("MeteorOre");
                    go.transform.position = pos;
                    var node = go.AddComponent<OreNode>();
                    node.oreItemId = "iron_ore";
                }
            }
        }

        // --- Treasure Chest ---
        private static void SpawnTreasureChest()
        {
            var player = GameSession.Instance?.Player;
            if (player == null) return;
            var angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            var pos   = player.transform.position + new Vector3(Mathf.Cos(angle) * 50f, 0, Mathf.Sin(angle) * 50f);

            GameEvents.Notify("💰 A hidden treasure chest appeared nearby!", new Color(1f, 0.9f, 0.2f));
            TreasureChest.CreateAt(pos);
        }

        // --- Blood Moon ---
        private static void ActivateBloodMoon()
        {
            GameEvents.Notify("🌑 BLOOD MOON RISES! All monsters are stronger tonight!", new Color(0.9f, 0.1f, 0.1f));
            DayNightCycle.Instance.TimeOfDay = 22f;
            VfxSystem.Burst(Vector3.up * 100f, new Color(0.8f, 0.1f, 0f), 50, 50f, 0.5f);
        }

        // --- Earthquake ---
        private static void TriggerEarthquake()
        {
            GameEvents.Notify("💥 EARTHQUAKE! The ground shakes!", new Color(0.7f, 0.5f, 0.3f));
            Instance?.StartCoroutine(ShakeCoroutine());
            // Spawn ore nodes
            var player = GameSession.Instance?.Player;
            if (player == null) return;
            for (int i = 0; i < 4; i++)
            {
                var pos = player.transform.position + Random.insideUnitSphere * 30f;
                pos.y = 0;
                var go = new GameObject("EarthOre");
                go.transform.position = pos;
                var node = go.AddComponent<OreNode>();
                node.oreItemId = "iron_ore";
            }
        }

        private static IEnumerator ShakeCoroutine()
        {
            var cam = Camera.main;
            var orig = cam.transform.localPosition;
            float t = 0;
            while (t < 3f)
            {
                cam.transform.localPosition = orig + Random.insideUnitSphere * 0.3f;
                t += Time.deltaTime;
                yield return null;
            }
            cam.transform.localPosition = orig;
        }
    }
}
