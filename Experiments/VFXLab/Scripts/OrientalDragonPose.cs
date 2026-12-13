using System.Collections.Generic;
using UnityEngine;

namespace VFXLab
{
    public sealed class OrientalDragonPose : MonoBehaviour
    {
        public MeshFilter body;
        public Transform head;
        public Transform[] legs, crests;
        private Mesh mesh;
        private readonly Vector3[] vertices = new Vector3[48 * 8 * 6];
        private readonly Vector3[] path = new Vector3[49];
        public Vector3 FlamePosition(int i) => path[12 + i * 10] + Vector3.up * .18f;

        public void Draw(Vector3[] points, float radius, float fade, float age)
        {
            System.Array.Copy(points, path, 49);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Oriental fire dragon / faceted flexible body" };
                mesh.MarkDynamic(); mesh.subMeshCount = 2;
                var skin = new List<int>(); var belly = new List<int>();
                for (int r = 0; r < 48; r++) for (int s = 0; s < 8; s++)
                    for (int j = 0; j < 6; j++) (s >= 4 && s <= 6 ? belly : skin).Add((r * 8 + s) * 6 + j);
                mesh.vertices = vertices; mesh.SetTriangles(skin, 0); mesh.SetTriangles(belly, 1);
                body.sharedMesh = mesh;
            }
            int index = 0;
            for (int r = 0; r < 48; r++) for (int s = 0; s < 8; s++)
            {
                Vector3 a = Surface(points, r, s, radius * fade), b = Surface(points, r + 1, s, radius * fade);
                Vector3 c = Surface(points, r + 1, s + 1, radius * fade), d = Surface(points, r, s + 1, radius * fade);
                vertices[index++] = body.transform.InverseTransformPoint(a); vertices[index++] = body.transform.InverseTransformPoint(d); vertices[index++] = body.transform.InverseTransformPoint(b);
                vertices[index++] = body.transform.InverseTransformPoint(d); vertices[index++] = body.transform.InverseTransformPoint(c); vertices[index++] = body.transform.InverseTransformPoint(b);
            }
            mesh.vertices = vertices; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            head.position = points[48]; head.rotation = Frame(points, 48); head.localScale = Vector3.one * fade;
            for (int i = 0; i < crests.Length; i++)
            {
                int r = 5 + i * 2; var frame = Frame(points, r);
                float thickness = Width(r) * radius * fade;
                crests[i].position = points[r] + frame * Vector3.up * thickness;
                crests[i].rotation = frame;
                crests[i].localScale = Vector3.one * fade * (.45f + .55f * Width(r));
            }
            for (int i = 0; i < legs.Length; i++)
            {
                int r = i < 2 ? 38 : 24; float side = i % 2 == 0 ? -1 : 1;
                var frame = Frame(points, r);
                legs[i].position = points[r] + frame * new Vector3(side * radius * Width(r) * fade * .75f, -.07f * fade, 0);
                legs[i].rotation = frame * Quaternion.Euler(Mathf.Sin(age * 6 + i) * 12, 0, side * (8 + Mathf.Sin(age * 5 + i) * 8));
                legs[i].localScale = Vector3.one * fade;
            }
        }
        private static float Width(int r) => Mathf.Lerp(.045f, 1f, Mathf.Pow(r / 48f, .55f));
        private static Quaternion Frame(Vector3[] p, int r)
        {
            Vector3 tangent = p[Mathf.Min(48, r + 1)] - p[Mathf.Max(0, r - 1)];
            return Quaternion.LookRotation(tangent.sqrMagnitude > .000001f ? tangent : Vector3.right, Vector3.up);
        }
        private static Vector3 Surface(Vector3[] p, int r, int s, float radius)
        {
            float a = s * Mathf.PI / 4f;
            return p[r] + Frame(p, r) * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius * Width(r);
        }
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
