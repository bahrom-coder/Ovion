using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public enum FurnitureType { Bed, Table, Chair, Shelf, Chest, Torch, Rug }

    public sealed class FurnitureItem
    {
        public FurnitureType Type;
        public string ItemId;
        public int    Cost;
    }

    /// <summary>Uy ichiga mebel joylash tizimi.</summary>
    public sealed class FurniturePlacement : MonoBehaviour
    {
        public static FurniturePlacement Instance { get; private set; }

        private static readonly List<FurnitureItem> _catalogue = new List<FurnitureItem>
        {
            new FurnitureItem { Type = FurnitureType.Bed,   ItemId = "furniture_bed",   Cost = 80  },
            new FurnitureItem { Type = FurnitureType.Table, ItemId = "furniture_table", Cost = 40  },
            new FurnitureItem { Type = FurnitureType.Chair, ItemId = "furniture_chair", Cost = 20  },
            new FurnitureItem { Type = FurnitureType.Shelf, ItemId = "furniture_shelf", Cost = 30  },
            new FurnitureItem { Type = FurnitureType.Chest, ItemId = "furniture_chest", Cost = 60  },
            new FurnitureItem { Type = FurnitureType.Torch, ItemId = "furniture_torch", Cost = 15  },
            new FurnitureItem { Type = FurnitureType.Rug,   ItemId = "furniture_rug",   Cost = 25  },
        };

        private void Awake() => Instance = this;

        public static bool Place(FurnitureType type, Vector3 pos, float yaw, PlayerCharacter player)
        {
            var item = _catalogue.Find(f => f.Type == type);
            if (item == null) return false;

            var inv = player.Inventory?.Inventory;
            if (inv == null || !inv.Has(item.ItemId, 1))
            {
                GameEvents.Notify($"Need 1x {item.ItemId} to place.", GameEvents.WarnColor);
                return false;
            }

            inv.Remove(item.ItemId, 1);
            SpawnFurniture(type, pos, yaw);
            GameEvents.Notify($"{type} placed!", GameEvents.GoodColor);
            return true;
        }

        private static void SpawnFurniture(FurnitureType type, Vector3 pos, float yaw)
        {
            switch (type)
            {
                case FurnitureType.Bed:
                    Bed.CreateAt(pos);
                    break;
                case FurnitureType.Torch:
                    var torch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    torch.name = "Torch";
                    torch.transform.position   = pos;
                    torch.transform.localScale = new Vector3(0.08f, 0.6f, 0.08f);
                    torch.GetComponent<Renderer>().material.color = new Color(0.4f, 0.2f, 0.05f);
                    var light = torch.AddComponent<Light>();
                    light.type  = LightType.Point;
                    light.range = 8f;
                    light.color = new Color(1f, 0.6f, 0.2f);
                    light.intensity = 2f;
                    break;
                default:
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = type.ToString();
                    go.transform.position  = pos;
                    go.transform.rotation  = Quaternion.Euler(0, yaw, 0);
                    switch (type)
                    {
                        case FurnitureType.Table: go.transform.localScale = new Vector3(1.5f, 0.8f, 0.8f); go.GetComponent<Renderer>().material.color = new Color(0.5f, 0.3f, 0.15f); break;
                        case FurnitureType.Chair: go.transform.localScale = new Vector3(0.6f, 1.0f, 0.6f); go.GetComponent<Renderer>().material.color = new Color(0.4f, 0.25f, 0.1f);  break;
                        case FurnitureType.Shelf: go.transform.localScale = new Vector3(1.2f, 1.5f, 0.3f); go.GetComponent<Renderer>().material.color = new Color(0.5f, 0.35f, 0.15f); break;
                        case FurnitureType.Chest: go.transform.localScale = new Vector3(0.8f, 0.6f, 0.5f); go.GetComponent<Renderer>().material.color = new Color(0.4f, 0.3f, 0.15f);  break;
                        case FurnitureType.Rug:   go.transform.localScale = new Vector3(2f, 0.02f, 2f);    go.GetComponent<Renderer>().material.color = new Color(0.6f, 0.1f, 0.1f);   break;
                    }
                    break;
            }
        }
    }
}
