using UnityEngine;

namespace VFXLab
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RootBranchGrowth : MonoBehaviour
    {
        [SerializeField, Range(6, 28)] private int mainBranches = 18;
        [SerializeField, Range(12, 32)] private int segments = 24;
        private const int Sides = 7;
        private Mesh mesh;
        private Vector3[] vertices, normals;
        private Vector2[] uv;
        public int BranchCount => mainBranches * 2;
        public float Growth { get; private set; }

        public void AnimateGrowth(float time, float charge)
        {
            EnsureMesh();
            float retreat = 1f - Ramp(5.8f, 7.2f, time);
            float coil = Ramp(0.65f, 2.8f, time);
            Growth = Ramp(0f, 3.2f, time) * retreat;
            for (int branch = 0; branch < BranchCount; branch++)
            {
                int parent = branch % mainBranches;
                bool fork = branch >= mainBranches;
                float delay = (parent % 6) * 0.085f + (fork ? 0.9f : 0f);
                float growth = Ramp(delay, delay + (fork ? 1.9f : 1.75f), time) * retreat;
                float thickness = fork ? 0.045f : Mathf.Lerp(0.085f, 0.14f, Noise(parent, 3f));
                thickness *= 1f + charge * 0.18f;
                for (int ring = 0; ring <= segments; ring++)
                {
                    float fraction = ring / (float)segments;
                    float along = fraction * growth;
                    Vector3 center = Point(parent, fork, along, coil, time, charge);
                    Vector3 tangent = (Point(parent, fork, Mathf.Min(1.005f, along + 0.004f), coil, time, charge) - center).normalized;
                    Vector3 axis = Mathf.Abs(tangent.y) > 0.92f ? Vector3.right : Vector3.up;
                    Vector3 right = Vector3.Cross(tangent, axis).normalized;
                    Vector3 up = Vector3.Cross(right, tangent).normalized;
                    float radius = thickness * Mathf.Pow(1f - fraction, 0.75f) + 0.004f;
                    radius *= Ramp(0f, 0.12f, growth);
                    for (int side = 0; side < Sides; side++)
                    {
                        float angle = side * Mathf.PI * 2f / Sides;
                        Vector3 normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                        int index = (branch * (segments + 1) + ring) * Sides + side;
                        vertices[index] = center + normal * radius;
                        normals[index] = normal;
                    }
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        private Vector3 Point(int branch, bool fork, float s, float coil, float time, float charge)
        {
            if (fork)
            {
                float split = 0.42f + Noise(branch, 7f) * 0.22f;
                Vector3 start = Point(branch, false, split, coil, time, charge);
                float forkAngle = branch * 2.399963f + s * (branch % 2 == 0 ? 3f : -3f) * coil;
                return start + new Vector3(Mathf.Cos(forkAngle), 0f, Mathf.Sin(forkAngle)) * (0.55f * Mathf.Sin(s * Mathf.PI * 0.85f))
                    + Vector3.up * s * (0.65f + Noise(branch, 9f) * 0.55f);
            }
            float seed = Noise(branch, 2f);
            float angleBase = branch * 2.399963f;
            float climb = Ramp(0.17f, 1f, s);
            float direction = branch % 3 == 0 ? -1f : 1f;
            float angle = angleBase + direction * coil * climb * (2.4f + seed * 2.2f);
            float radius = Mathf.Lerp(1.8f + seed * 0.65f, 0.4f + Noise(branch, 5f) * 0.38f, Ramp(0f, 0.75f, s));
            // A small terminal curl and uneven heights break up a regular cylindrical cage.
            float tip = Ramp(0.72f, 1f, s);
            radius += Mathf.Sin(tip * Mathf.PI * 2f) * 0.15f * coil;
            float height = (1.55f + Noise(branch, 4f) * 0.85f + charge * 0.25f) * Mathf.Pow(climb, 0.85f);
            height += Mathf.Sin(s * 11f + branch) * 0.055f * climb;
            float sway = Mathf.Sin(time * 1.6f + branch * 1.7f) * 0.025f * climb * coil;
            return new Vector3(Mathf.Cos(angle) * radius + sway, -0.25f + height, Mathf.Sin(angle) * radius);
        }

        private void EnsureMesh()
        {
            if (mesh != null) return;
            int count = BranchCount * (segments + 1) * Sides;
            vertices = new Vector3[count];
            normals = new Vector3[count];
            uv = new Vector2[count];
            var bark = new System.Collections.Generic.List<int>();
            var tips = new System.Collections.Generic.List<int>();
            for (int branch = 0; branch < BranchCount; branch++)
                for (int ring = 0; ring <= segments; ring++)
                    for (int side = 0; side < Sides; side++)
                    {
                        int index = (branch * (segments + 1) + ring) * Sides + side;
                        uv[index] = new Vector2(side / (float)Sides, ring / (float)segments * 3f);
                        if (ring == segments) continue;
                        var triangles = ring >= segments - 5 ? tips : bark;
                        int next = (branch * (segments + 1) + ring) * Sides + (side + 1) % Sides;
                        triangles.Add(index); triangles.Add(index + Sides); triangles.Add(next);
                        triangles.Add(next); triangles.Add(index + Sides); triangles.Add(next + Sides);
                    }
            mesh = new Mesh { name = "Lab roots / animated branches", subMeshCount = 2 };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.SetTriangles(bark, 0);
            mesh.SetTriangles(tips, 1);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private static float Noise(int seed, float salt) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + salt * 78.233f) * 43758.5453f, 1f);
        private static float Ramp(float start, float end, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
