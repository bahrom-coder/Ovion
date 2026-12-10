using NUnit.Framework;

namespace Ovion.Tests
{
    public class SurvivalTests
    {
        [Test]
        public void Damage_ReducesHealth_AndArmorMitigatesPhysical()
        {
            var s = new SurvivalStats();
            Assert.AreEqual(20f, s.ApplyDamage(20f, DamageType.Physical), 0.001f);
            Assert.AreEqual(80f, s.Health.Current, 0.001f);
            s.Armor = 50f;
            Assert.AreEqual(10f, s.ApplyDamage(20f, DamageType.Physical), 0.001f, "50 armour halves physical damage");
            Assert.Less(s.ApplyDamage(20f, DamageType.Fire), 20f);
            Assert.AreEqual(5f, s.ApplyDamage(5f, DamageType.Fall), 0.001f, "fall damage ignores armour");
        }

        [Test]
        public void LethalDamage_KillsOnce_AndBlocksFurtherDamage()
        {
            var s = new SurvivalStats();
            int deaths = 0;
            s.Died += () => deaths++;
            s.ApplyDamage(500f, DamageType.Physical);
            Assert.IsTrue(s.IsDead);
            Assert.AreEqual(0f, s.Health.Current);
            s.ApplyDamage(10f, DamageType.Physical);
            Assert.AreEqual(1, deaths);
            Assert.AreEqual(0f, s.Heal(50f), "dead players cannot be healed");
        }

        [Test]
        public void Revive_RestoresHealthAndNeeds()
        {
            var s = new SurvivalStats();
            s.Hunger.Set(0f);
            s.Kill();
            s.Revive(0.6f, 40f);
            Assert.IsFalse(s.IsDead);
            Assert.AreEqual(60f, s.Health.Current, 0.001f);
            Assert.AreEqual(40f, s.Hunger.Current, 0.001f);
        }

        [Test]
        public void Needs_DecreaseOverTime_AndStarvationHurts()
        {
            var s = new SurvivalStats();
            s.TickNeeds(60f, 20f, 0f);
            Assert.Less(s.Hunger.Current, 100f);
            Assert.Less(s.Thirst.Current, s.Hunger.Current, "thirst drains faster than hunger");
            s.Hunger.Set(0f);
            s.Thirst.Set(0f);
            float before = s.Health.Current;
            s.TickNeeds(5f, 20f, 0f);
            Assert.Less(s.Health.Current, before);
        }

        [Test]
        public void Cold_LowersBodyTemperature_AndWarmthPreventsIt()
        {
            var cold = new SurvivalStats();
            for (int i = 0; i < 120; i++) cold.TickNeeds(1f, -15f, 0f);
            Assert.Less(cold.BodyTemperature, 35.5f);
            Assert.IsTrue(cold.IsCold);

            var warm = new SurvivalStats();
            for (int i = 0; i < 120; i++) warm.TickNeeds(1f, -15f, 25f);
            Assert.GreaterOrEqual(warm.BodyTemperature, 36.9f);
        }

        [Test]
        public void Stamina_SpendAndRegenerate()
        {
            var s = new SurvivalStats();
            Assert.IsTrue(s.TrySpendStamina(60f));
            Assert.IsFalse(s.TrySpendStamina(50f), "not enough stamina left");
            s.TickRegen(0.5f); // still within regen delay
            Assert.AreEqual(40f, s.Stamina.Current, 0.001f);
            s.TickRegen(2f);
            Assert.Greater(s.Stamina.Current, 40f);
        }

        [Test]
        public void Consume_FoodRestoresNeeds()
        {
            var db = TestContent.Activate();
            var s = new SurvivalStats();
            s.Hunger.Set(10f);
            Assert.IsTrue(s.Consume(db.GetItem("cooked_meat")));
            Assert.AreEqual(10f + db.GetItem("cooked_meat").restoreHunger, s.Hunger.Current, 0.001f);
            Assert.IsFalse(s.Consume(db.GetItem("wood")), "non-food has no effect");
        }

        [Test]
        public void Shield_AbsorbsDamageFirst()
        {
            var st = new StatusEffects();
            st.Apply(StatusType.Shield, 30f, 10f, Team.Player);
            Assert.AreEqual(0f, st.AbsorbWithShield(20f), 0.001f);
            Assert.AreEqual(15f, st.AbsorbWithShield(25f), 0.001f);
            Assert.IsFalse(st.HasShield);
        }

        [Test]
        public void Burn_DealsDamageOverTime_AndSlowReducesSpeed()
        {
            var st = new StatusEffects();
            st.Apply(StatusType.Burn, 4f, 2f, Team.Hostile);
            st.Apply(StatusType.Slow, 0.5f, 2f, Team.Hostile);
            Assert.AreEqual(0.5f, st.SpeedMultiplier, 0.001f);
            float total = 0f;
            for (int i = 0; i < 30; i++) total += st.Tick(0.1f);
            Assert.AreEqual(8f, total, 1.01f);
            Assert.AreEqual(1f, st.SpeedMultiplier, 0.001f, "slow expired");
        }
    }
}
