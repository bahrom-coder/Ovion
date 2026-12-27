using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    [Serializable]
    public struct BuildingSave
    {
        public string pieceId;
        public Vector3 position;
        public float yaw;
        public bool open;
        public float health;
    }

    /// <summary>
    /// A placed modular building piece. Handles its procedural mesh, door opening, campfire warmth/light,
    /// damage and deconstruction (refunding the item).
    /// </summary>
    public sealed class BuildingPiece : MonoBehaviour, IInteractable
    {
        public static readonly List<BuildingPiece> All = new List<BuildingPiece>();
        public BuildingPieceDefinition Definition { get; private set; }
        public bool IsOpen { get; private set; }
        public float Health { get; private set; } = 100f;
        public const float MaxHealth = 100f;

        private Transform _doorLeaf;
        private float _doorAngle;
        private Light _fireLight;
        private ParticleSystem _fire;

        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        // Chest storage component (set after placement)
        public ChestStorage Storage { get; private set; }

        public static BuildingPiece Create(BuildingPieceDefinition def, Vector3 position, float yaw, bool preview = false)
        {
            var go = new GameObject(def.displayName);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var piece = go.AddComponent<BuildingPiece>();
            piece.Definition = def;
            piece.BuildVisual(preview);
            if (!preview)
            {
                Layers.SetLayerRecursive(go, Layers.Building);
                All.Add(piece);
                if (def.shape == BuildingShape.Campfire) EnvironmentQuery.HeatSources.Add(go.transform);
                if (def.shape == BuildingShape.Chest) piece.Storage = go.AddComponent<ChestStorage>();
            }
            return piece;
        }

        private void OnDestroy()
        {
            All.Remove(this);
            EnvironmentQuery.HeatSources.Remove(transform);
        }

        public static Mesh GetMesh(BuildingPieceDefinition def, string part = "main")
        {
            string key = def.id + "/" + part;
            if (MeshCache.TryGetValue(key, out var m) && m != null) return m;
            var b = new MeshBuilder();
            Vector3 s = def.size;
            Color a = def.primaryColor, c = def.secondaryColor;
            switch (def.shape)
            {
                case BuildingShape.Wall:
                    BuildPlanks(b, s, a, c, false);
                    break;
                case BuildingShape.Floor:
                    // Planks along X with a frame.
                    int planks = 5;
                    for (int i = 0; i < planks; i++)
                    {
                        float z = -s.z * 0.5f + (i + 0.5f) * s.z / planks;
                        b.AddBox(new Vector3(0, s.y * 0.5f, z), new Vector3(s.x, s.y, s.z / planks * 0.94f), i % 2 == 0 ? a : Color.Lerp(a, c, 0.4f));
                    }
                    b.AddBox(new Vector3(0, -0.15f, 0), new Vector3(s.x * 0.95f, 0.3f, 0.15f), c);
                    break;
                case BuildingShape.Door:
                    if (part == "leaf")
                    {
                        b.AddBox(new Vector3(0.5f, 1.05f, 0), new Vector3(1f, 2.1f, 0.1f), Color.Lerp(a, c, 0.3f));
                        b.AddBox(new Vector3(0.85f, 1.05f, 0.07f), new Vector3(0.08f, 0.08f, 0.06f), new Color(0.9f, 0.75f, 0.35f));
                        b.AddBox(new Vector3(0.5f, 1.6f, 0.05f), new Vector3(0.9f, 0.1f, 0.03f), c);
                        b.AddBox(new Vector3(0.5f, 0.5f, 0.05f), new Vector3(0.9f, 0.1f, 0.03f), c);
                    }
                    else
                    {
                        // Frame: two framed side panels and a moulded lintel around a 1 m opening.
                        float side = (s.x - 1.1f) * 0.5f;
                        b.AddBox(new Vector3(-s.x * 0.5f + side * 0.5f, s.y * 0.5f, 0), new Vector3(side, s.y, s.z), a);
                        b.AddBox(new Vector3(s.x * 0.5f - side * 0.5f, s.y * 0.5f, 0), new Vector3(side, s.y, s.z), a);
                        b.AddBox(new Vector3(-0.56f, s.y * 0.46f, 0), new Vector3(0.08f, s.y * 0.92f, s.z + 0.05f), c);
                        b.AddBox(new Vector3(0.56f, s.y * 0.46f, 0), new Vector3(0.08f, s.y * 0.92f, s.z + 0.05f), c);
                        b.AddBox(new Vector3(0, s.y - 0.2f, 0), new Vector3(1.18f, 0.4f, s.z), a);
                        b.AddBox(new Vector3(0, s.y - 0.06f, 0), new Vector3(s.x + 0.06f, 0.14f, s.z + 0.06f), c);
                        b.AddBox(new Vector3(-s.x * 0.5f + 0.07f, s.y * 0.5f, 0), new Vector3(0.14f, s.y, s.z + 0.04f), c);
                        b.AddBox(new Vector3(s.x * 0.5f - 0.07f, s.y * 0.5f, 0), new Vector3(0.14f, s.y, s.z + 0.04f), c);
                    }
                    break;
                case BuildingShape.Campfire:
                    for (int i = 0; i < 8; i++)
                    {
                        float ang = i / 8f * Mathf.PI * 2f;
                        b.AddSphere(new Vector3(Mathf.Cos(ang) * 0.5f, 0.1f, Mathf.Sin(ang) * 0.5f), new Vector3(0.18f, 0.14f, 0.18f), a, 1, 0.2f, i);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        var rot = Quaternion.Euler(0, i * 45f, 70f);
                        b.AddCylinder(new Vector3(0, 0.08f, 0) + rot * new Vector3(0, -0.3f, 0), 0.6f, 0.06f, 0.05f, 6, c, true, rot);
                    }
                    b.AddSphere(new Vector3(0, 0.1f, 0), new Vector3(0.25f, 0.08f, 0.25f), new Color(0.25f, 0.2f, 0.18f), 1);
                    break;
                case BuildingShape.Forge:
                    // Stone base + anvil top
                    b.AddBox(new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 0.9f), a);
                    b.AddBox(new Vector3(0, 0.95f, 0), new Vector3(0.9f, 0.1f, 0.65f), c);
                    b.AddBox(new Vector3(0, 1.05f, 0), new Vector3(0.7f, 0.1f, 0.5f), c);
                    // Chimney
                    b.AddBox(new Vector3(0.3f, 1.4f, 0), new Vector3(0.3f, 0.8f, 0.3f), new Color(0.3f, 0.3f, 0.32f));
                    break;
                case BuildingShape.Workbench:
                    // Table top + legs
                    b.AddBox(new Vector3(0, 0.75f, 0), new Vector3(1.4f, 0.1f, 0.7f), a);
                    for (int i = 0; i < 4; i++)
                    {
                        float lx = (i % 2 == 0 ? -1 : 1) * 0.6f;
                        float lz = (i < 2 ? -1 : 1) * 0.28f;
                        b.AddBox(new Vector3(lx, 0.35f, lz), new Vector3(0.1f, 0.7f, 0.1f), c);
                    }
                    // Tools on top
                    b.AddBox(new Vector3(-0.3f, 0.85f, 0.1f), new Vector3(0.08f, 0.08f, 0.5f), new Color(0.75f, 0.78f, 0.85f));
                    break;
                case BuildingShape.AlchemyTable:
                    // Dark table with flask
                    b.AddBox(new Vector3(0, 0.75f, 0), new Vector3(1.2f, 0.08f, 0.6f), new Color(0.25f, 0.4f, 0.25f));
                    for (int i = 0; i < 4; i++)
                    {
                        float lx = (i % 2 == 0 ? -1 : 1) * 0.5f;
                        float lz = (i < 2 ? -1 : 1) * 0.24f;
                        b.AddBox(new Vector3(lx, 0.35f, lz), new Vector3(0.08f, 0.7f, 0.08f), c);
                    }
                    // Flask
                    b.AddSphere(new Vector3(0, 0.95f, 0), new Vector3(0.18f, 0.22f, 0.18f), new Color(0.3f, 0.9f, 0.5f));
                    b.AddBox(new Vector3(0, 1.1f, 0), new Vector3(0.06f, 0.18f, 0.06f), a);
                    break;
                case BuildingShape.Chest:
                    // Box with lid edge
                    b.AddBox(new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.6f, 0.65f), a);
                    b.AddBox(new Vector3(0, 0.63f, 0), new Vector3(0.9f, 0.06f, 0.65f), c);
                    b.AddBox(new Vector3(0, 0.6f, 0), new Vector3(0.1f, 0.08f, 0.08f), new Color(0.8f, 0.65f, 0.2f));
                    break;
                case BuildingShape.Stairs:
                    int steps = 4;
                    for (int i = 0; i < steps; i++)
                        b.AddBox(new Vector3(0, (i + 0.5f) * s.y / steps, -s.z * 0.5f + (i + 0.5f) * s.z / steps),
                            new Vector3(s.x, s.y / steps, s.z / steps), Color.Lerp(a, c, (float)i / steps));
                    break;
                case BuildingShape.Roof:
                    // Pitched shingle roof sloping from a high ridge at -Z down to overhanging eaves at +Z.
                    Color roofDark = Color.Lerp(c, Color.black, 0.2f);
                    Color shingleA = Color.Lerp(a, new Color(0.55f, 0.30f, 0.22f), 0.35f);
                    Color shingleB = Color.Lerp(shingleA, c, 0.25f);
                    float dz = s.z + 0.18f;
                    float dy = s.y * 0.88f;
                    float slopeLen = Mathf.Sqrt(dz * dz + dy * dy);
                    float pitch = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
                    var roofRot = Quaternion.Euler(pitch, 0f, 0f);
                    Vector3 mid = new Vector3(0f, 0.05f + dy * 0.5f, 0.09f);
                    b.AddBox(mid, new Vector3(s.x + 0.06f, 0.14f, slopeLen), c, roofRot);
                    // Layered overlapping shingle boards along the slope
                    for (int row = 0; row < 3; row++)
                    {
                        float t = (row - 1f) / 3f;
                        Vector3 p = mid + roofRot * new Vector3(0f, 0.08f, t * slopeLen * 0.94f);
                        b.AddBox(p, new Vector3(s.x + 0.08f, 0.07f, slopeLen * 0.36f), row % 2 == 0 ? shingleA : shingleB, roofRot);
                    }
                    // Timber ridge cap & fascia trim
                    b.AddBox(new Vector3(0f, 0.05f + dy, -s.z * 0.5f), new Vector3(s.x + 0.08f, 0.18f, 0.22f), roofDark);
                    b.AddBox(new Vector3(0f, 0.06f, s.z * 0.5f + 0.16f), new Vector3(s.x + 0.08f, 0.11f, 0.10f), roofDark);
                    // Rafter tie & end gable beams so eaves feel supported
                    b.AddBox(new Vector3(0f, 0.08f, 0f), new Vector3(s.x - 0.06f, 0.14f, s.z), c);
                    b.AddBox(new Vector3(-s.x * 0.45f, dy * 0.38f, -s.z * 0.15f), new Vector3(0.12f, dy * 0.72f, 0.12f), c);
                    b.AddBox(new Vector3(s.x * 0.45f, dy * 0.38f, -s.z * 0.15f), new Vector3(0.12f, dy * 0.72f, 0.12f), c);
                    break;
            }
            m = b.ToMesh("Piece_" + key);
            MeshCache[key] = m;
            return m;
        }

        private static void BuildPlanks(MeshBuilder b, Vector3 s, Color a, Color c, bool skipMiddle)
        {
            int planks = 5;
            for (int i = 0; i < planks; i++)
            {
                float x = -s.x * 0.5f + (i + 0.5f) * s.x / planks;
                b.AddBox(new Vector3(x, s.y * 0.5f, 0), new Vector3(s.x / planks * 0.94f, s.y, s.z), i % 2 == 0 ? a : Color.Lerp(a, c, 0.28f));
            }
            // Corner posts + top header + bottom sill + cross braces on both faces
            b.AddBox(new Vector3(-s.x * 0.5f + 0.07f, s.y * 0.5f, 0), new Vector3(0.14f, s.y, s.z + 0.04f), c);
            b.AddBox(new Vector3(s.x * 0.5f - 0.07f, s.y * 0.5f, 0), new Vector3(0.14f, s.y, s.z + 0.04f), c);
            b.AddBox(new Vector3(0, s.y - 0.07f, 0), new Vector3(s.x + 0.04f, 0.14f, s.z + 0.05f), c);
            b.AddBox(new Vector3(0, 0.07f, 0), new Vector3(s.x + 0.04f, 0.14f, s.z + 0.05f), c);
            b.AddBox(new Vector3(0, s.y * 0.52f, 0), new Vector3(s.x - 0.12f, 0.12f, s.z + 0.03f), c);
        }

        private void BuildVisual(bool preview)
        {
            var def = Definition;
            var mat = preview ? MaterialLibrary.GhostValid : MaterialLibrary.PropsStatic;
            gameObject.AddComponent<MeshFilter>().sharedMesh = GetMesh(def);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;

            if (!preview)
            {
                // Colliders approximate the shape (doors leave the opening free).
                if (def.shape == BuildingShape.Door)
                {
                    float side = (def.size.x - 1.1f) * 0.5f;
                    AddBox(new Vector3(-def.size.x * 0.5f + side * 0.5f, def.size.y * 0.5f, 0), new Vector3(side, def.size.y, def.size.z));
                    AddBox(new Vector3(def.size.x * 0.5f - side * 0.5f, def.size.y * 0.5f, 0), new Vector3(side, def.size.y, def.size.z));
                    AddBox(new Vector3(0, def.size.y - 0.2f, 0), new Vector3(1.1f, 0.4f, def.size.z));
                }
                else if (def.shape == BuildingShape.Campfire)
                {
                    var col = gameObject.AddComponent<CapsuleCollider>();
                    col.radius = 0.65f;
                    col.height = 0.6f;
                    col.center = new Vector3(0, 0.3f, 0);
                }
                else AddBox(new Vector3(0, def.size.y * 0.5f, 0), def.size);
            }

            if (def.shape == BuildingShape.Door)
            {
                var leaf = new GameObject("DoorLeaf");
                leaf.transform.SetParent(transform, false);
                leaf.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
                leaf.AddComponent<MeshFilter>().sharedMesh = GetMesh(def, "leaf");
                leaf.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (!preview)
                {
                    var bc = leaf.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0.5f, 1.05f, 0);
                    bc.size = new Vector3(1f, 2.1f, 0.1f);
                }
                _doorLeaf = leaf.transform;
            }
            if (def.shape == BuildingShape.Campfire && !preview)
            {
                _fire = VfxSystem.CreateLoop(transform, new Vector3(0, 0.25f, 0), new Color(1f, 0.55f, 0.15f), 22f, 0.45f, 1.2f, 0.9f, 0.2f, -0.15f);
                VfxSystem.CreateLoop(transform, new Vector3(0, 0.8f, 0), new Color(1f, 0.85f, 0.4f), 6f, 0.08f, 1.5f, 1.4f, 0.25f, -0.05f);
                var lightGo = new GameObject("FireLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = new Vector3(0, 1f, 0);
                _fireLight = lightGo.AddComponent<Light>();
                _fireLight.type = LightType.Point;
                _fireLight.color = new Color(1f, 0.62f, 0.3f);
                _fireLight.range = 11f;
                _fireLight.intensity = 3f;
                _fireLight.shadows = LightShadows.None;
            }
        }

        private void AddBox(Vector3 center, Vector3 size)
        {
            var bc = gameObject.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        public string GetPrompt(IInteractor interactor)
        {
            if (Definition == null) return string.Empty;
            string decon = $"[X] Deconstruct {Definition.displayName}";
            switch (Definition.shape)
            {
                case BuildingShape.Door: return (IsOpen ? "[E] Close door" : "[E] Open door") + "     " + decon;
                case BuildingShape.Campfire: return "[E] Cook / smelt     " + decon;
                case BuildingShape.Forge: return $"[E] Use {Definition.displayName}     " + decon;
                case BuildingShape.Workbench: return $"[E] Use {Definition.displayName}     " + decon;
                case BuildingShape.AlchemyTable: return $"[E] Use {Definition.displayName}     " + decon;
                case BuildingShape.Chest: return "[E] Open chest     " + decon;
                default: return decon;
            }
        }

        public void Interact(IInteractor interactor)
        {
            if (Definition == null) return;
            switch (Definition.shape)
            {
                case BuildingShape.Door: SetOpen(!IsOpen); break;
                case BuildingShape.Campfire:
                    UIManager.Instance?.OpenCraftingAtStation(CraftingStation.None); break;
                case BuildingShape.Forge:
                    UIManager.Instance?.OpenCraftingAtStation(CraftingStation.Forge); break;
                case BuildingShape.Workbench:
                    UIManager.Instance?.OpenCraftingAtStation(CraftingStation.Workbench); break;
                case BuildingShape.AlchemyTable:
                    UIManager.Instance?.OpenCraftingAtStation(CraftingStation.AlchemyTable); break;
                case BuildingShape.Chest:
                    UIManager.Instance?.OpenChest(Storage); break;
            }
        }

        public void SetOpen(bool open)
        {
            if (Definition == null || Definition.shape != BuildingShape.Door) return;
            IsOpen = open;
            AudioService.Play("door", transform.position, 0.7f);
            enabled = true;
        }

        /// <summary>Damage from hostile sources (future raids); at zero health the piece breaks without refund.</summary>
        public void Damage(float power, Vector3 point)
        {
            if (Definition == null) return;
            Health -= power;
            AudioService.Play("hit_wood", point, 0.7f);
            VfxSystem.Burst(point, Definition.primaryColor, 6, 2.5f, 0.12f);
            if (Health <= 0f)
            {
                GameEvents.Notify($"{Definition.displayName} was destroyed.", GameEvents.WarnColor);
                Destroy(gameObject);
            }
        }

        /// <summary>Removes the piece and refunds its item.</summary>
        public void Deconstruct(PlayerInventory refundTo)
        {
            if (Definition == null) return;
            if (refundTo != null && !string.IsNullOrEmpty(Definition.itemId)) refundTo.Give(Definition.itemId, 1, transform.position);
            VfxSystem.Burst(transform.position + Vector3.up, Definition.primaryColor, 20, 4f, 0.2f);
            AudioService.Play("build", transform.position, 0.8f, 0.8f);
            Destroy(gameObject);
        }

        private void Update()
        {
            if (_doorLeaf != null)
            {
                float target = IsOpen ? -100f : 0f;
                _doorAngle = Mathf.MoveTowards(_doorAngle, target, 300f * Time.deltaTime);
                _doorLeaf.localRotation = Quaternion.Euler(0f, _doorAngle, 0f);
                if (Mathf.Approximately(_doorAngle, target) && _fireLight == null) enabled = false;
            }
            if (_fireLight != null)
                _fireLight.intensity = 2.6f + Mathf.PerlinNoise(Time.time * 6f, transform.position.x) * 1.2f;
        }

        public BuildingSave ToSave() => new BuildingSave
        {
            pieceId = Definition != null ? Definition.id : string.Empty,
            position = transform.position,
            yaw = transform.eulerAngles.y,
            open = IsOpen,
            health = Health
        };

        public static void ClearAll()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i] != null) Destroy(All[i].gameObject);
            All.Clear();
            EnvironmentQuery.HeatSources.Clear();
        }

        public void RestoreState(bool open, float health)
        {
            Health = health <= 0f ? MaxHealth : Mathf.Min(MaxHealth, health);
            if (open && Definition != null && Definition.shape == BuildingShape.Door)
            {
                IsOpen = true;
                _doorAngle = -100f;
                if (_doorLeaf != null) _doorLeaf.localRotation = Quaternion.Euler(0f, _doorAngle, 0f);
            }
        }
    }
}
