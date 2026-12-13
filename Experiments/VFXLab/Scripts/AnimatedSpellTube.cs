using UnityEngine;

namespace VFXLab
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class AnimatedSpellTube : MonoBehaviour
    {
        private const int Rings = 49, Sides = 8;
        private Mesh mesh;
        private readonly Vector3[] vertices = new Vector3[Rings * Sides];
        private readonly Vector3[] normals = new Vector3[Rings * Sides];
        public void Draw(Vector3[] centers, float radius, float fade)
        {
            if (mesh == null)
            {
                mesh = new Mesh { name = "Lab / animated serpent body" };
                mesh.MarkDynamic();
                var triangles = new int[(Rings - 1) * Sides * 6];
                int p = 0;
                for (int r = 0; r < Rings - 1; r++)
                    for (int s = 0; s < Sides; s++)
                    {
                        int a = r * Sides + s, b = r * Sides + (s + 1) % Sides;
                        triangles[p++] = a; triangles[p++] = a + Sides; triangles[p++] = b;
                        triangles[p++] = b; triangles[p++] = a + Sides; triangles[p++] = b + Sides;
                    }
                mesh.vertices = vertices;
                mesh.triangles = triangles;
                GetComponent<MeshFilter>().sharedMesh = mesh;
            }
            for (int r = 0; r < Rings; r++)
            {
                Vector3 tangent = (centers[Mathf.Min(r + 1, Rings - 1)] - centers[Mathf.Max(0, r - 1)]).normalized;
                if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;
                Vector3 right = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 up = Vector3.Cross(right, tangent);
                float width = radius * Mathf.Pow(r / (float)(Rings - 1), 0.65f) * fade;
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / Sides;
                    Vector3 n = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    vertices[r * Sides + s] = transform.InverseTransformPoint(centers[r] + n * width);
                    normals[r * Sides + s] = transform.InverseTransformDirection(n);
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
