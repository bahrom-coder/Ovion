using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// The player's spellcasting: owns the SpellBook and SpellCaster, the selected spell (Q cycles,
    /// spell menu selects) and RMB casting toward the crosshair. Spell XP is earned per cast and per
    /// point of damage dealt.
    /// </summary>
    public sealed class PlayerMagic : MonoBehaviour
    {
        public SpellBook Book { get; } = new SpellBook();
        public SpellCaster Caster { get; private set; }
        public string ActiveSpellId { get; private set; }
        public bool IsAiming { get; private set; }

        public SpellDefinition ActiveSpell => ContentDatabase.Active != null ? ContentDatabase.Active.GetSpell(ActiveSpellId) : null;

        public event System.Action ActiveSpellChanged;

        private PlayerCharacter _player;
        private ThirdPersonCamera _cam;
        private float _aimTimer;
        private float _failMessageCooldown;

        public const float XpPerCast = 6f;
        public const float XpPerDamage = 0.5f;

        public void Initialize(PlayerCharacter player, ThirdPersonCamera cam)
        {
            _player = player;
            _cam = cam;
            Caster = new SpellCaster(Book, player.Vitals.Stats.Mana, UnityClock.Instance)
            {
                IsDeadCheck = () => _player == null || !_player.Vitals.IsAlive
            };
            Book.LeveledUp += (id, level) =>
            {
                var def = ContentDatabase.Active?.GetSpell(id);
                GameEvents.Notify($"{(def != null ? def.displayName : id)} reached level {level}!", GameEvents.MagicColor);
                GameEvents.RaiseSpellLevelUp(id, level);
                AudioService.PlayUI("levelup", 0.6f);
            };
        }

        /// <summary>Teaches every player spell in the content database (V1: all ten starter spells are known).</summary>
        public void LearnStarterSpells()
        {
            var db = ContentDatabase.Active;
            if (db == null) return;
            foreach (var s in db.spells)
                if (s != null && s.playerSpell) Book.Learn(s.id);
            if (string.IsNullOrEmpty(ActiveSpellId) && Book.Count > 0) SetActiveSpell(Book.LearnedIds[0]);
        }

        public void SetActiveSpell(string id)
        {
            if (!Book.Knows(id)) return;
            ActiveSpellId = id;
            ActiveSpellChanged?.Invoke();
        }

        public void CycleSpell(int direction)
        {
            var ids = Book.LearnedIds;
            if (ids.Count == 0) return;
            int idx = 0;
            for (int i = 0; i < ids.Count; i++) if (ids[i] == ActiveSpellId) idx = i;
            idx = (idx + direction + ids.Count) % ids.Count;
            SetActiveSpell(ids[idx]);
            AudioService.PlayUI("ui_click", 0.4f);
        }

        private void Update()
        {
            if (_player == null) return;
            if (_failMessageCooldown > 0f) _failMessageCooldown -= Time.deltaTime;
            if (_aimTimer > 0f)
            {
                _aimTimer -= Time.deltaTime;
                if (_aimTimer <= 0f)
                {
                    IsAiming = false;
                    _player.Controller.FaceCamera = false;
                }
            }
            if (!InputReader.GameplayEnabled || !_player.Vitals.IsAlive) return;
            if (InputReader.Pressed(GameAction.CycleSpell)) CycleSpell(InputReader.Held(GameAction.Sprint) ? -1 : 1);
            if (InputReader.Pressed(GameAction.Cast)) TryCastActive();
        }

        /// <summary>Casts the active spell toward the crosshair. Returns the cast result.</summary>
        public CastResult TryCastActive()
        {
            var def = ActiveSpell;
            var result = Caster.TryCast(def);
            if (result != CastResult.Ok)
            {
                if (_failMessageCooldown <= 0f && result != CastResult.Dead)
                {
                    GameEvents.Notify(SpellCaster.Describe(result), GameEvents.WarnColor);
                    AudioService.PlayUI("cast_fail", 0.5f);
                    _failMessageCooldown = 0.6f;
                }
                return result;
            }
            int level = Book.GetLevel(def.id);
            Vector3 handPos = _player.Rig != null && _player.Rig.HandR != null ? _player.Rig.HandR.position : transform.position + Vector3.up * 1.4f;
            Vector3 origin = transform.position + Vector3.up * 1.45f + transform.forward * 0.6f;
            if (_cam != null)
            {
                Vector3 camFwd = _cam.transform.forward;
                camFwd.y = 0;
                origin = transform.position + Vector3.up * 1.45f + (camFwd.sqrMagnitude > 0.01f ? camFwd.normalized : transform.forward) * 0.7f;
            }
            Vector3 aim = _cam != null ? _cam.AimPoint(def.range, Layers.HitMask) : origin + transform.forward * def.range;
            if (def.delivery == SpellDelivery.Teleport && _cam != null)
                aim = _cam.AimPoint(def.range, Layers.GroundMask);

            _player.Controller.FaceCamera = true;
            IsAiming = true;
            _aimTimer = 0.6f;
            _player.Animation.PlayCast();
            VfxSystem.Burst(handPos, def.primaryColor, 8, 1.5f, 0.15f, 0f);

            var ctx = new SpellContext
            {
                spell = def,
                level = level,
                team = Team.Player,
                caster = _player.Vitals,
                casterObject = gameObject,
                onDamageDealt = OnSpellDamage
            };
            SpellExecutor.Execute(ctx, origin, aim);
            NetworkSession.Record(PlayerCommandType.CastSpell, def.id, aim);
            Book.AddXp(def.id, XpPerCast, def.maxLevel);
            return CastResult.Ok;
        }

        private void OnSpellDamage(SpellDefinition def, float damage)
        {
            if (def != null) Book.AddXp(def.id, damage * XpPerDamage, def.maxLevel);
        }

        public List<SpellSave> ToSave() => Book.ToSave();

        public void LoadFrom(List<SpellSave> saves, string activeSpell)
        {
            Book.LoadFrom(saves, id => ContentDatabase.Active != null ? ContentDatabase.Active.GetSpell(id) : null);
            // Make sure newly added content spells are known even in old saves.
            LearnStarterSpells();
            if (Book.Knows(activeSpell)) SetActiveSpell(activeSpell);
            Caster.ResetCooldowns();
        }
    }
}
