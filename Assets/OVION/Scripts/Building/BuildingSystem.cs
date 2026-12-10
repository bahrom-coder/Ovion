using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Placement-based building: ghost preview, grid and piece-to-piece snapping (walls on floor edges,
    /// floors next to floors, walls stacked on walls), validation (support, overlap, distance, water),
    /// rotation, construction from inventory items, deconstruction with refund, and save/load.
    /// </summary>
    public sealed class BuildingSystem : MonoBehaviour
    {
        public static BuildingSystem Instance { get; private set; }

        public bool IsPlacing => _preview != null && _preview.gameObject.activeSelf;
        public bool PlacementValid { get; private set; }
        public string StatusText { get; private set; } = string.Empty;

        private PlayerCharacter _player;
        private ThirdPersonCamera _cam;
        private BuildingPiece _preview;
        private BuildingPieceDefinition _previewDef;
        private float _yaw;
        private Vector3 _placePos;
        private float _placeYaw;
        private static readonly Collider[] OverlapBuffer = new Collider[16];
        private Transform _root;

        public void Initialize(PlayerCharacter player, ThirdPersonCamera cam)
        {
            Instance = this;
            _player = player;
            _cam = cam;
            _root = new GameObject("Buildings").transform;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_preview != null) Destroy(_preview.gameObject);
        }

        private void Update()
        {
            if (_player == null) return;
            if (InputReader.GameplayEnabled && _player.Vitals.IsAlive && InputReader.Pressed(GameAction.Deconstruct)) TryDeconstruct();

            var item = _player.Inventory.SelectedItem;
            var def = item != null && item.IsPlaceable && ContentDatabase.Active != null ? ContentDatabase.Active.GetBuildingPiece(item.placeablePieceId) : null;
            if (def == null || !InputReader.GameplayEnabled || !_player.Vitals.IsAlive)
            {
                HidePreview();
                return;
            }
            EnsurePreview(def);
            if (InputReader.Pressed(GameAction.Rotate)) _yaw = (_yaw + (def.rotationStep > 0f ? def.rotationStep : 90f)) % 360f;

            ComputePlacement(def);
            _preview.transform.SetPositionAndRotation(_placePos, Quaternion.Euler(0f, _placeYaw, 0f));
            SetPreviewMaterial(PlacementValid);

            if (PlacementValid && InputReader.Pressed(GameAction.Attack)) Place(def);
        }

        private void EnsurePreview(BuildingPieceDefinition def)
        {
            if (_preview != null && _previewDef == def)
            {
                if (!_preview.gameObject.activeSelf) _preview.gameObject.SetActive(true);
                return;
            }
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = BuildingPiece.Create(def, Vector3.zero, 0f, true);
            _preview.name = "BuildPreview";
            Layers.SetLayerRecursive(_preview.gameObject, Layers.Preview);
            foreach (var r in _preview.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _previewDef = def;
        }

        private void HidePreview()
        {
            if (_preview != null && _preview.gameObject.activeSelf) _preview.gameObject.SetActive(false);
            StatusText = string.Empty;
        }

        private void SetPreviewMaterial(bool valid)
        {
            var mat = valid ? MaterialLibrary.GhostValid : MaterialLibrary.GhostInvalid;
            foreach (var r in _preview.GetComponentsInChildren<MeshRenderer>())
                if (r.sharedMaterial != mat) r.sharedMaterial = mat;
        }

        /// <summary>Determines the snapped position/rotation and whether placement is allowed.</summary>
        private void ComputePlacement(BuildingPieceDefinition def)
        {
            PlacementValid = false;
            Ray ray = _cam != null ? _cam.AimRay : new Ray(_player.transform.position + Vector3.up * 1.6f, _player.transform.forward);
            float maxDist = (_cam != null ? _cam.CurrentDistance : 0f) + def.maxPlaceDistance + 2f;
            if (!Physics.Raycast(ray, out var hit, maxDist, Layers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                _placePos = ray.origin + ray.direction * Mathf.Min(maxDist, 6f);
                _placeYaw = _yaw;
                StatusText = "Aim at the ground to build";
                return;
            }

            var other = hit.collider.GetComponentInParent<BuildingPiece>();
            bool snapped = other != null && other.Definition != null && SnapToPiece(def, other, hit.point);
            if (!snapped)
            {
                Vector3 p = hit.point;
                if (def.gridSize > 0f)
                {
                    float g = def.gridSize;
                    if (def.shape == BuildingShape.Floor)
                    {
                        p.x = Mathf.Floor(p.x / g) * g + g * 0.5f;
                        p.z = Mathf.Floor(p.z / g) * g + g * 0.5f;
                    }
                    else
                    {
                        // Walls sit on grid lines: snap the axis perpendicular to the wall to a line.
                        bool alongX = Mathf.Abs(Mathf.DeltaAngle(_yaw, 0f)) < 45f || Mathf.Abs(Mathf.DeltaAngle(_yaw, 180f)) < 45f;
                        if (alongX)
                        {
                            p.x = Mathf.Floor(p.x / g) * g + g * 0.5f;
                            p.z = Mathf.Round(p.z / g) * g;
                        }
                        else
                        {
                            p.x = Mathf.Round(p.x / g) * g;
                            p.z = Mathf.Floor(p.z / g) * g + g * 0.5f;
                        }
                    }
                }
                p.y = FootprintGroundHeight(def, p, _yaw, hit.point.y);
                if (def.shape == BuildingShape.Wall || def.shape == BuildingShape.Door) p.y -= 0.15f; // sink slightly into terrain
                _placePos = p;
                _placeYaw = _yaw;
            }

            PlacementValid = Validate(def, out string reason);
            StatusText = PlacementValid ? $"[LMB] Place {def.displayName}   [R] Rotate   [X] Deconstruct" : reason;
        }

        private float FootprintGroundHeight(BuildingPieceDefinition def, Vector3 center, float yaw, float fallback)
        {
            if (def.shape == BuildingShape.Wall || def.shape == BuildingShape.Door) return fallback;
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            float hx = def.size.x * 0.45f, hz = def.size.z * 0.45f;
            float best = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = center + rot * new Vector3(i % 2 == 0 ? -hx : hx, 0, i < 2 ? -hz : hz);
                if (Physics.Raycast(corner + Vector3.up * 4f, Vector3.down, out var h, 10f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                    best = Mathf.Max(best, h.point.y);
            }
            return best > float.MinValue ? best : fallback;
        }

        /// <summary>Snaps to an existing piece. Returns false if no sensible snap exists.</summary>
        private bool SnapToPiece(BuildingPieceDefinition def, BuildingPiece other, Vector3 hitPoint)
        {
            var od = other.Definition;
            Transform t = other.transform;
            Vector3 local = t.InverseTransformPoint(hitPoint);
            float baseYaw = t.eulerAngles.y;

            if (od.shape == BuildingShape.Floor)
            {
                float top = od.size.y;
                if (def.shape == BuildingShape.Wall || def.shape == BuildingShape.Door)
                {
                    // Nearest floor edge.
                    bool xEdge = Mathf.Abs(local.x) / od.size.x > Mathf.Abs(local.z) / od.size.z;
                    Vector3 edge = xEdge ? new Vector3(Mathf.Sign(local.x) * od.size.x * 0.5f, top, 0) : new Vector3(0, top, Mathf.Sign(local.z) * od.size.z * 0.5f);
                    _placePos = t.TransformPoint(edge);
                    _placeYaw = baseYaw + (xEdge ? 90f : 0f) + (_yaw >= 180f ? 180f : 0f);
                    return true;
                }
                if (def.shape == BuildingShape.Floor)
                {
                    bool onTop = local.y > od.size.y * 0.6f;
                    Vector3 dir;
                    if (onTop)
                    {
                        // Extend toward the aim direction from the floor centre.
                        dir = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? new Vector3(Mathf.Sign(local.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(local.z));
                        if (new Vector2(local.x, local.z).magnitude < od.size.x * 0.25f) return false;
                    }
                    else dir = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? new Vector3(Mathf.Sign(local.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(local.z));
                    _placePos = t.TransformPoint(Vector3.Scale(dir, od.size));
                    _placeYaw = baseYaw;
                    return true;
                }
                if (def.shape == BuildingShape.Campfire)
                {
                    _placePos = new Vector3(hitPoint.x, t.position.y + top, hitPoint.z);
                    _placeYaw = _yaw;
                    return true;
                }
            }
            if ((od.shape == BuildingShape.Wall || od.shape == BuildingShape.Door) && (def.shape == BuildingShape.Wall))
            {
                // Stack walls, or extend sideways when aiming at the wall's end.
                if (Mathf.Abs(local.x) > od.size.x * 0.35f && local.y < od.size.y * 0.8f)
                {
                    _placePos = t.TransformPoint(new Vector3(Mathf.Sign(local.x) * od.size.x, 0, 0));
                    _placeYaw = baseYaw;
                    return true;
                }
                _placePos = t.position + Vector3.up * od.size.y;
                _placeYaw = baseYaw;
                return true;
            }
            if ((od.shape == BuildingShape.Wall || od.shape == BuildingShape.Door) && def.shape == BuildingShape.Floor)
            {
                // Floor/ceiling on top of a wall, extending to the side the player is on.
                Vector3 side = Vector3.Dot(t.forward, _player.transform.position - t.position) > 0f ? Vector3.forward : Vector3.back;
                _placePos = t.TransformPoint(new Vector3(0, od.size.y, side.z * def.size.z * 0.5f));
                _placeYaw = baseYaw;
                return true;
            }
            return false;
        }

        private bool Validate(BuildingPieceDefinition def, out string reason)
        {
            reason = string.Empty;
            Vector3 p = _placePos;
            if (Vector3.Distance(p, _player.transform.position) > def.maxPlaceDistance + 1.5f)
            {
                reason = "Too far away";
                return false;
            }
            if (Services.TryGet<WorldGenerator>(out var gen))
            {
                if (p.y < gen.SeaLevel - 0.3f)
                {
                    reason = "Cannot build under water";
                    return false;
                }
                if (!gen.InsideRegion(p.x, p.z, 4f))
                {
                    reason = "Outside the explored region";
                    return false;
                }
            }
            Quaternion rot = Quaternion.Euler(0, _placeYaw, 0);
            Vector3 half = def.size * 0.5f;
            // Shrink so pieces may touch at edges/corners but not overlap.
            Vector3 shrunk = new Vector3(Mathf.Max(0.05f, half.x - 0.2f), Mathf.Max(0.05f, half.y - 0.1f), Mathf.Max(0.04f, half.z - 0.08f));
            Vector3 center = p + rot * new Vector3(0, half.y + 0.02f, 0);
            int n = Physics.OverlapBoxNonAlloc(center, shrunk, OverlapBuffer, rot, Layers.BuildBlockMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (OverlapBuffer[i] == null || OverlapBuffer[i].transform.IsChildOf(_preview.transform)) continue;
                reason = OverlapBuffer[i].gameObject.layer == Layers.Player ? "You are in the way" : "Blocked";
                return false;
            }
            if (def.requiresSupport)
            {
                bool supported = Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 1.6f, Layers.GroundMask, QueryTriggerInteraction.Ignore);
                if (!supported)
                {
                    reason = "Needs support below";
                    return false;
                }
            }
            if (!_player.Inventory.Inventory.Has(def.itemId, 1))
            {
                reason = $"No {def.displayName} in inventory";
                return false;
            }
            return true;
        }

        private void Place(BuildingPieceDefinition def)
        {
            int slot = _player.Inventory.SelectedSlot;
            var stack = _player.Inventory.Inventory[slot];
            if (stack.IsEmpty || stack.itemId != def.itemId)
            {
                if (!_player.Inventory.Inventory.Remove(def.itemId, 1)) return;
            }
            else _player.Inventory.Inventory.RemoveAt(slot, 1);
            var piece = Spawn(def, _placePos, _placeYaw);
            _player.Animation.PlayGather();
            AudioService.Play("build", _placePos, 0.9f);
            VfxSystem.Burst(_placePos + Vector3.up * 0.5f, new Color(1f, 0.9f, 0.6f), 16, 3f, 0.2f);
            NetworkSession.Record(PlayerCommandType.PlaceBuilding, def.id, _placePos);
            if (def.shape == BuildingShape.Campfire) GameEvents.Notify("Campfire lit! Craft near it to cook and smelt.", GameEvents.GoodColor);
            if (piece != null && GameSession.Instance != null) GameSession.Instance.Progress.piecesBuilt++;
        }

        public BuildingPiece Spawn(BuildingPieceDefinition def, Vector3 position, float yaw)
        {
            var piece = BuildingPiece.Create(def, position, yaw);
            if (_root != null) piece.transform.SetParent(_root, true);
            return piece;
        }

        private void TryDeconstruct()
        {
            if (_cam == null) return;
            Ray ray = _cam.AimRay;
            if (!Physics.Raycast(ray, out var hit, _cam.CurrentDistance + PlayerInteraction.Reach + 1f, 1 << Layers.Building, QueryTriggerInteraction.Ignore)) return;
            var piece = hit.collider.GetComponentInParent<BuildingPiece>();
            if (piece == null) return;
            if (Vector3.Distance(hit.point, _player.transform.position + Vector3.up) > PlayerInteraction.Reach + 1.5f) return;
            NetworkSession.Record(PlayerCommandType.RemoveBuilding, piece.Definition != null ? piece.Definition.id : "", piece.transform.position);
            piece.Deconstruct(_player.Inventory);
        }

        public List<BuildingSave> ToSave()
        {
            var list = new List<BuildingSave>(BuildingPiece.All.Count);
            foreach (var p in BuildingPiece.All)
                if (p != null && p.Definition != null) list.Add(p.ToSave());
            return list;
        }

        public void LoadFrom(List<BuildingSave> saves)
        {
            BuildingPiece.ClearAll();
            if (saves == null || ContentDatabase.Active == null) return;
            foreach (var s in saves)
            {
                var def = ContentDatabase.Active.GetBuildingPiece(s.pieceId);
                if (def == null) continue;
                var piece = Spawn(def, s.position, s.yaw);
                piece.RestoreState(s.open, s.health);
            }
        }
    }
}
