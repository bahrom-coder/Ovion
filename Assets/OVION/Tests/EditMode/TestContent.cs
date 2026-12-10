using UnityEngine;

namespace Ovion.Tests
{
    /// <summary>Shared fixtures: the default content database made active for a test.</summary>
    public static class TestContent
    {
        public static ContentDatabase Activate()
        {
            var db = DefaultContent.Build();
            ContentDatabase.SetActive(db);
            return db;
        }

        public static Inventory NewInventory(ContentDatabase db, int size = 8) => new Inventory(size, db.GetItem);
    }
}
