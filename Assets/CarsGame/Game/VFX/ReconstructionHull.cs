using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RacingGame
{
    internal sealed class ReconstructionHull
    {
        private static readonly int ScanPlane = Shader.PropertyToID("_ScanPlane");
        private MaterialPropertyBlock block;
        private readonly List<(MeshRenderer renderer, Mesh mesh)> parts = new List<(MeshRenderer, Mesh)>();
        private Transform car;
        private Material material;

        public void Begin(Transform target, Transform fxRoot)
        {
            Clear();
            if (material == null) material = Resources.Load<Material>("FX_ReconstructionHull");
            if (material == null || material.shader == null || !material.shader.isSupported) return;
            block ??= new MaterialPropertyBlock();
            car = target;
            foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.forceRenderingOff || (fxRoot != null && renderer.transform.IsChildOf(fxRoot))) continue;
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                parts.Add((renderer, filter.sharedMesh));
                renderer.forceRenderingOff = true;
            }
        }

        public void Draw(float scan, float halfLength)
        {
            if (car == null || scan <= 0f) return;
            if (scan >= 1f) { Clear(); return; }
            float cut = Mathf.Lerp(-halfLength, halfLength, scan);
            Matrix4x4 toCar = car.worldToLocalMatrix;
            var draw = new RenderParams(material) { matProps = block, shadowCastingMode = ShadowCastingMode.Off };
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var (renderer, mesh) = parts[i];
                if (renderer == null || mesh == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                var matrix = renderer.localToWorldMatrix;
                // Project the mesh-local bounds onto the scan axis, including turret yaw and spinning wheels.
                Vector4 z = (toCar * matrix).GetRow(2);
                var bounds = mesh.bounds;
                float centre = Vector3.Dot(z, bounds.center) + z.w;
                var e = bounds.extents;
                float radius = Mathf.Abs(z.x) * e.x + Mathf.Abs(z.y) * e.y + Mathf.Abs(z.z) * e.z;
                if (cut < centre - radius) continue;
                if (cut >= centre + radius)
                {
                    renderer.forceRenderingOff = false;
                    parts.RemoveAt(i);
                    continue;
                }

                block.SetVector(ScanPlane, new Vector4(-z.x, -z.y, -z.z, cut - z.w));
                draw.layer = renderer.gameObject.layer;
                draw.worldBounds = renderer.bounds;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    Graphics.RenderMesh(draw, mesh, sub, matrix);
            }
        }

        public void Clear()
        {
            foreach (var part in parts)
                if (part.renderer != null) part.renderer.forceRenderingOff = false;
            parts.Clear();
            car = null;
        }
    }
}
