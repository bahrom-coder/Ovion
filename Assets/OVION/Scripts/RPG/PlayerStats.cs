using UnityEngine;

namespace Ovion
{
    /// <summary>O'yinchi statistikasi — qancha o'ldirdi, yurilgan masofа va h.k.</summary>
    public sealed class PlayerStats : MonoBehaviour
    {
        public static PlayerStats Instance { get; private set; }

        public int   TotalKills      { get; private set; }
        public int   DungeonsCleared { get; private set; }
        public int   BossKills       { get; private set; }
        public int   FishCaught      { get; private set; }
        public int   OresMined       { get; private set; }
        public int   ItemsCrafted    { get; private set; }
        public int   MealsCoooked    { get; private set; }
        public float DistanceTraveled{ get; private set; }
        public float TimePlayed      { get; private set; }
        public int   DeathCount      { get; private set; }

        private Vector3 _lastPos;

        private void Awake()
        {
            Instance = this;
            _lastPos = transform.position;
        }

        private void Update()
        {
            TimePlayed += Time.deltaTime;
            float moved = Vector3.Distance(transform.position, _lastPos);
            if (moved < 10f) DistanceTraveled += moved;
            _lastPos = transform.position;
        }

        public void OnKill(bool isBoss = false)
        {
            TotalKills++;
            if (isBoss) { BossKills++; AchievementSystem.Track("world_boss"); }
            AchievementSystem.Track("first_kill");
            AchievementSystem.Track("kill_100");
            AchievementSystem.Track("kill_1000");
        }

        public void OnFishCaught()   { FishCaught++;   AchievementSystem.Track("fish_50"); }
        public void OnOreMined()     { OresMined++;    AchievementSystem.Track("mine_100"); }
        public void OnItemCrafted()  { ItemsCrafted++; AchievementSystem.Track("craft_50"); }
        public void OnMealCooked()   { MealsCoooked++; AchievementSystem.Track("cook_20"); }
        public void OnDeath()        => DeathCount++;
        public void OnDungeonFloor(int floor)
        {
            AchievementSystem.Track("dungeon_10",  floor >= 10  ? 1 : 0);
            AchievementSystem.Track("dungeon_50",  floor >= 50  ? 1 : 0);
        }
    }
}
