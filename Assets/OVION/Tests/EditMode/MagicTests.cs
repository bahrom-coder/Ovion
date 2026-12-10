using NUnit.Framework;

namespace Ovion.Tests
{
    public class MagicTests
    {
        private ContentDatabase _db;
        private ManualClock _clock;
        private SpellBook _book;
        private Vital _mana;
        private SpellCaster _caster;

        [SetUp]
        public void SetUp()
        {
            _db = TestContent.Activate();
            _clock = new ManualClock { Now = 100 };
            _book = new SpellBook();
            _mana = new Vital(100f);
            _caster = new SpellCaster(_book, _mana, _clock);
        }

        [Test]
        public void AllTenStarterSpellsExist_AndAreDataDriven()
        {
            string[] ids = { "fireball", "ice_shard", "lightning_bolt", "healing_light", "wind_slash", "earth_spike", "magic_shield", "teleport", "water_blast", "dark_energy" };
            foreach (var id in ids)
            {
                var s = _db.GetSpell(id);
                Assert.IsNotNull(s, id);
                Assert.IsTrue(s.playerSpell, id);
                Assert.Greater(s.manaCost, 0f, id);
                Assert.Greater(s.cooldown, 0f, id);
            }
        }

        [Test]
        public void Cast_ConsumesMana()
        {
            var fire = _db.GetSpell("fireball");
            _book.Learn(fire.id);
            Assert.AreEqual(CastResult.Ok, _caster.TryCast(fire));
            Assert.AreEqual(100f - fire.GetManaCost(1), _mana.Current, 0.001f);
        }

        [Test]
        public void Cast_FailsWithoutMana_AndDoesNotSpend()
        {
            var bolt = _db.GetSpell("lightning_bolt");
            _book.Learn(bolt.id);
            _mana.Set(bolt.manaCost - 1f);
            Assert.AreEqual(CastResult.NotEnoughMana, _caster.TryCast(bolt));
            Assert.AreEqual(bolt.manaCost - 1f, _mana.Current, 0.001f);
            Assert.AreEqual(0f, _caster.CooldownRemaining(bolt.id), "no cooldown started on failure");
        }

        [Test]
        public void Cooldown_BlocksRecast_UntilElapsed()
        {
            var ice = _db.GetSpell("ice_shard");
            _book.Learn(ice.id);
            Assert.AreEqual(CastResult.Ok, _caster.TryCast(ice));
            Assert.AreEqual(CastResult.OnCooldown, _caster.TryCast(ice));
            _clock.Advance(ice.GetCooldown(1) * 0.5f);
            Assert.AreEqual(CastResult.OnCooldown, _caster.TryCast(ice));
            Assert.Greater(_caster.CooldownRemaining(ice.id), 0f);
            _clock.Advance(ice.GetCooldown(1));
            Assert.AreEqual(CastResult.Ok, _caster.TryCast(ice));
        }

        [Test]
        public void Cooldowns_AreIndependentPerSpell()
        {
            var a = _db.GetSpell("fireball");
            var b = _db.GetSpell("ice_shard");
            _book.Learn(a.id);
            _book.Learn(b.id);
            Assert.AreEqual(CastResult.Ok, _caster.TryCast(a));
            Assert.AreEqual(CastResult.Ok, _caster.TryCast(b));
        }

        [Test]
        public void UnlearnedSpell_CannotBeCast()
        {
            Assert.AreEqual(CastResult.NotLearned, _caster.TryCast(_db.GetSpell("teleport")));
            Assert.AreEqual(CastResult.UnknownSpell, _caster.TryCast(null));
        }

        [Test]
        public void Experience_LevelsUp_AndImprovesSpell()
        {
            var fire = _db.GetSpell("fireball");
            _book.Learn(fire.id);
            int levelUps = 0;
            _book.LeveledUp += (id, lvl) => levelUps++;
            Assert.IsTrue(_book.AddXp(fire.id, SpellBook.XpForNextLevel(1) + 1f, fire.maxLevel));
            Assert.AreEqual(2, _book.GetLevel(fire.id));
            Assert.AreEqual(1, levelUps);
            Assert.Greater(fire.GetDamage(2), fire.GetDamage(1));
            Assert.Less(fire.GetManaCost(2), fire.GetManaCost(1));
        }

        [Test]
        public void Experience_StopsAtMaxLevel()
        {
            var fire = _db.GetSpell("fireball");
            _book.Learn(fire.id);
            _book.AddXp(fire.id, 1_000_000f, fire.maxLevel);
            Assert.AreEqual(fire.maxLevel, _book.GetLevel(fire.id));
            Assert.IsFalse(_book.AddXp(fire.id, 100f, fire.maxLevel));
        }

        [Test]
        public void SpellBook_SaveRoundTrip()
        {
            _book.Learn("fireball");
            _book.Learn("teleport");
            _book.AddXp("fireball", 50f, 10);
            var saved = _book.ToSave();
            saved.Add(new SpellSave { id = "removed_spell", level = 3 });
            var restored = new SpellBook();
            restored.LoadFrom(saved, _db.GetSpell);
            Assert.IsTrue(restored.Knows("fireball"));
            Assert.IsTrue(restored.Knows("teleport"));
            Assert.IsFalse(restored.Knows("removed_spell"));
            Assert.AreEqual(_book.GetLevel("fireball"), restored.GetLevel("fireball"));
        }
    }
}
