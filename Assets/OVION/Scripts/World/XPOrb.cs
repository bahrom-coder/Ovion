using UnityEngine;

namespace Ovion
{
    /// <summary>O'ldirish/mining dan tushuvchi XP shar — yaqinlashsa yig'iladi.</summary>
    public sealed class XPOrb : MonoBehaviour
    {
        public int Amount = 5;

        private float _lifetime = 30f;
        private float _bobOffset;
        private static readonly float PickupRadius = 3f;

        private void Awake() => _bobOffset = Random.Range(0f, Mathf.PI * 2f);

        private void Update()
        {
            // Bob animation
            transform.position += Vector3.up * Mathf.Sin(Time.time * 3f + _bobOffset) * 0.003f;
            transform.Rotate(0, 180f * Time.deltaTime, 0);

            // Auto-collect
            var player = GameSession.Instance?.Player;
            if (player != null)
            {
                float dist = Vector3.Distance(transform.position, player.transform.position);
                if (dist < PickupRadius)
                {
                    // Fly toward player
                    transform.position = Vector3.MoveTowards(
                        transform.position, player.transform.position + Vector3.up,
                        12f * Time.deltaTime);

                    if (dist < 0.8f) Collect(player);
                }
            }

            _lifetime -= Time.deltaTime;
            if (_lifetime <= 0) Destroy(gameObject);
        }

        private void Collect(PlayerCharacter player)
        {
            var exp = player.GetComponent<ExperienceSystem>() ??
                      GameSession.Instance?.Experience;
            exp?.AddXp(Amount);
            AudioService.PlayUI("pickup_xp", 0.5f);
            Destroy(gameObject);
        }

        public static void Spawn(Vector3 pos, int amount)
        {
            int remaining = amount;
            while (remaining > 0)
            {
                int chunk = Mathf.Min(remaining, Random.Range(3, 12));
                remaining -= chunk;

                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "XPOrb";
                go.transform.position = pos + Random.insideUnitSphere * 0.8f;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.12f, 0.28f, chunk / 12f);

                var r = go.GetComponent<Renderer>();
                r.material.color = Color.Lerp(new Color(0.4f, 1f, 0.4f), new Color(1f, 1f, 0.2f), chunk / 12f);

                // Glow
                var light = go.AddComponent<Light>();
                light.type      = LightType.Point;
                light.range     = 2.5f;
                light.intensity = 1.2f;
                light.color     = new Color(0.5f, 1f, 0.3f);

                var orb = go.AddComponent<XPOrb>();
                orb.Amount = chunk;

                // Pop velocity
                var rb = go.AddComponent<Rigidbody>();
                rb.AddForce(Random.insideUnitSphere * 4f + Vector3.up * 3f, ForceMode.Impulse);
                rb.useGravity = true;
            }
        }
    }
}
