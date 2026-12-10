using UnityEngine;

namespace Ovion
{
    public enum BuildingShape { Wall, Floor, Door, Campfire, Forge, Workbench, AlchemyTable, Chest, Stairs, Roof }

    /// <summary>Data for a placeable modular building piece.</summary>
    [CreateAssetMenu(menuName = "OVION/Building Piece Definition", fileName = "Piece_")]
    public sealed class BuildingPieceDefinition : ScriptableObject
    {
        public string id = "piece";
        public string displayName = "Piece";
        [Tooltip("Item consumed when placing and refunded on deconstruction.")]
        public string itemId = "";
        public BuildingShape shape = BuildingShape.Wall;
        public Vector3 size = new Vector3(2f, 2.5f, 0.25f);
        [Tooltip("Placement grid snapping (0 disables snapping).")]
        public float gridSize = 2f;
        public float rotationStep = 90f;
        public Color primaryColor = new Color(0.62f, 0.42f, 0.26f);
        public Color secondaryColor = new Color(0.45f, 0.3f, 0.18f);
        [Tooltip("Requires ground or another piece below the footprint.")]
        public bool requiresSupport = true;
        public float maxPlaceDistance = 7f;
    }
}
