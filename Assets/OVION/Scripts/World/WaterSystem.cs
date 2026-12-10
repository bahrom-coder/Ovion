using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Global water surface at sea level. Oceans, lakes and rivers all use it: the generator carves
    /// river beds and lake bowls below sea level so they fill automatically. The surface follows the
    /// camera in grid-sized steps so it is effectively infinite.
    /// </summary>
    public sealed class WaterSystem : MonoBehaviour
    {
        public static WaterSystem Instance { get; private set; }
        public float Level { get; private set; }
        public Transform Follow { get; set; }

        private const float Size = 900f;
        private const int Resolution = 90;
        private float _step;

        public static WaterSystem Create(float level)
        {
            var go = new GameObject("Water");
            go.layer = Layers.Water;
            var w = go.AddComponent<WaterSystem>();
            w.Level = level;
            w.BuildMesh();
            Instance = w;
            return w;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_farMesh != null) Destroy(_farMesh);
        }

        private GameObject _far;
        private Mesh _farMesh;
        private float _farExtent;

        /// <summary>
        /// Extends the sea to <paramref name="extent"/> metres around the camera with a flat ring outside the
        /// detailed wave mesh (the water is transparent, so the two must not overlap). 0 removes the ring.
        /// </summary>
        public void SetFarExtent(float extent)
        {
            float inner = Size * 0.5f;
            if (extent <= inner + 1f)
            {
                if (_far != null) _far.SetActive(false);
                _farExtent = 0f;
                return;
            }
            if (_far != null && Mathf.Approximately(extent, _farExtent))
            {
                _far.SetActive(true);
                return;
            }
            _farExtent = extent;
            if (_farMesh != null) Destroy(_farMesh);
            var b = new MeshBuilder();
            float R = extent;
            AddRect(b, -R, inner, R, R);       // north
            AddRect(b, -R, -R, R, -inner);     // south
            AddRect(b, inner, -inner, R, inner);   // east
            AddRect(b, -R, -inner, -inner, inner); // west
            _farMesh = b.ToMesh("WaterFarRing");
            _farMesh.bounds = new Bounds(Vector3.zero, new Vector3(R * 2f, 4f, R * 2f));
            if (_far == null)
            {
                _far = new GameObject("FarWater");
                _far.layer = gameObject.layer;
                _far.transform.SetParent(transform, false);
                _far.AddComponent<MeshFilter>();
                var mr = _far.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MaterialLibrary.Water;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            _far.GetComponent<MeshFilter>().sharedMesh = _farMesh;
            _far.SetActive(true);
        }

        /// <summary>Flat rectangle split into cells of at most 128 m so per-vertex effects interpolate well.</summary>
        private static void AddRect(MeshBuilder b, float x0, float z0, float x1, float z1)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 128f)), nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 128f));
            int start = b.VertexCount;
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                float px = Mathf.Lerp(x0, x1, x / (float)nx), pz = Mathf.Lerp(z0, z1, z / (float)nz);
                b.AddVertex(new Vector3(px, 0f, pz), Color.white, new Vector2(px / Size, pz / Size));
            }
            int vw = nx + 1;
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int i = start + z * vw + x;
                b.AddTriangle(i, i + vw, i + vw + 1);
                b.AddTriangle(i, i + vw + 1, i + 1);
            }
        }

        private void BuildMesh()
        {
            _step = Size / Resolution;
            var b = new MeshBuilder();
            int vw = Resolution + 1;
            float half = Size * 0.5f;
            for (int z = 0; z < vw; z++)
            for (int x = 0; x < vw; x++)
                b.AddVertex(new Vector3(x * _step - half, 0f, z * _step - half), Color.white, new Vector2(x / (float)Resolution, z / (float)Resolution));
            for (int z = 0; z < Resolution; z++)
            for (int x = 0; x < Resolution; x++)
            {
                int i = z * vw + x;
                b.AddTriangle(i, i + vw, i + vw + 1);
                b.AddTriangle(i, i + vw + 1, i + 1);
            }
            var mesh = b.ToMesh("WaterSurface");
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(Size, 4f, Size));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialLibrary.Water;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            transform.position = new Vector3(0f, Level, 0f);
        }

        private void LateUpdate()
        {
            if (Follow == null) return;
            Vector3 p = Follow.position;
            // Snap to the vertex grid so wave vertices don't swim as the surface moves.
            float sx = Mathf.Round(p.x / _step) * _step, sz = Mathf.Round(p.z / _step) * _step;
            transform.position = new Vector3(sx, Level, sz);
        }

        /// <summary>Depth of water above the terrain at a point (0 = dry).</summary>
        public static float DepthAt(WorldGenerator gen, Vector3 position)
        {
            if (gen == null) return 0f;
            float ground = gen.GetHeight(position.x, position.z);
            return Mathf.Max(0f, gen.SeaLevel - ground);
        }

        /// <summary>How far below the surface a point is (negative = above water).</summary>
        public static float Submersion(WorldGenerator gen, Vector3 position)
        {
            if (gen == null) return -1f;
            return gen.SeaLevel - position.y;
        }
    }
}
