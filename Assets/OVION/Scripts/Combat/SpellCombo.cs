using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public enum ComboEffect { Explosion, Freeze, Storm, Poison, BlindingLight }

    public readonly struct SpellComboRule
    {
        public readonly DamageType First;
        public readonly DamageType Second;
        public readonly ComboEffect Effect;
        public readonly float       BonusDamage;

        public SpellComboRule(DamageType a, DamageType b, ComboEffect fx, float bonus)
        { First = a; Second = b; Effect = fx; BonusDamage = bonus; }
    }

    /// <summary>Agar o'yinchi ketma-ket 2 sehrni 1.5s ichida qo'llasa — combo effekt.</summary>
    public sealed class SpellCombo : MonoBehaviour
    {
        public static SpellCombo Instance { get; private set; }

        private static readonly List<SpellComboRule> _rules = new List<SpellComboRule>
        {
            new SpellComboRule(DamageType.Fire,      DamageType.Ice,      ComboEffect.Explosion,    60f),
            new SpellComboRule(DamageType.Ice,       DamageType.Lightning, ComboEffect.Freeze,       40f),
            new SpellComboRule(DamageType.Lightning, DamageType.Wind,     ComboEffect.Storm,        50f),
            new SpellComboRule(DamageType.Dark,      DamageType.Light,    ComboEffect.BlindingLight, 70f),
            new SpellComboRule(DamageType.Fire,      DamageType.Dark,     ComboEffect.Poison,        35f),
        };

        private DamageType _lastSpell = DamageType.Physical;
        private float      _lastTime  = -99f;
        private const float Window    = 1.5f;

        private void Awake() => Instance = this;

        public void RegisterSpell(DamageType t, Vector3 hitPoint)
        {
            float now = Time.time;
            if (now - _lastTime < Window)
            {
                foreach (var r in _rules)
                {
                    if ((r.First == _lastSpell && r.Second == t) ||
                        (r.First == t && r.Second == _lastSpell))
                    {
                        TriggerCombo(r, hitPoint);
                        _lastTime = -99f;
                        return;
                    }
                }
            }
            _lastSpell = t;
            _lastTime  = now;
        }

        private void TriggerCombo(SpellComboRule r, Vector3 pos)
        {
            GameEvents.Notify($"COMBO: {r.Effect}! +{r.BonusDamage} dmg", new Color(1f, 0.6f, 1f));

            var aoe = Physics.OverlapSphere(pos, 5f);
            foreach (var c in aoe)
            {
                var dmg = c.GetComponentInParent<IDamageable>();
                if (dmg == null) continue;
                var info = new DamageInfo
                {
                    amount    = r.BonusDamage,
                    type      = DamageType.Arcane,
                    point     = pos,
                    direction = Vector3.up,
                    sourceTeam = Team.Player
                };
                dmg.TakeDamage(in info);
            }

            Color fx = r.Effect == ComboEffect.Explosion  ? Color.red  :
                       r.Effect == ComboEffect.Freeze      ? Color.cyan :
                       r.Effect == ComboEffect.Storm       ? Color.yellow :
                       r.Effect == ComboEffect.BlindingLight? Color.white : Color.green;

            VfxSystem.Burst(pos, fx, 40, 6f, 0.15f);
            AudioService.Play("explosion", pos, 1f, Random.Range(0.9f, 1.1f));
        }
    }
}
