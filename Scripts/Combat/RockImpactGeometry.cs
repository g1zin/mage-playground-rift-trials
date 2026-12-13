using System.Collections.Generic;
using UnityEngine;

// Deterministic faceted boulder, shared by the authored prefab and fallback runtime visual.
public static class RockImpactGeometry
{
    private static Mesh cached;
    private static Material[] materials;
    public static Mesh BuildMesh()
    {
        float t=(1+Mathf.Sqrt(5))/2;
        Vector3[] v={new Vector3(-1,t,0),new Vector3(1,t,0),new Vector3(-1,-t,0),new Vector3(1,-t,0),
            new Vector3(0,-1,t),new Vector3(0,1,t),new Vector3(0,-1,-t),new Vector3(0,1,-t),
            new Vector3(t,0,-1),new Vector3(t,0,1),new Vector3(-t,0,-1),new Vector3(-t,0,1)};
        int[] faces={0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
        var vertices=new List<Vector3>();var groups=new[]{new List<int>(),new List<int>(),new List<int>()};
        for(int i=0;i<faces.Length;i+=3)
        {
            Vector3 a=v[faces[i]].normalized,b=v[faces[i+1]].normalized,c=v[faces[i+2]].normalized;
            Vector3 ab=(a+b).normalized,bc=(b+c).normalized,ca=(c+a).normalized;
            Add(a,ab,ca,i,vertices,groups);Add(b,bc,ab,i+1,vertices,groups);
            Add(c,ca,bc,i+2,vertices,groups);Add(ab,bc,ca,i+3,vertices,groups);
        }
        var mesh=new Mesh { name="Impacto Rochoso / faceted boulder" };
        mesh.SetVertices(vertices);mesh.subMeshCount=3;
        for(int i=0;i<3;i++)mesh.SetTriangles(groups[i],i);
        mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    private static Vector3 Shape(Vector3 p)
    {
        float irregular=1+0.09f*Mathf.Sin(p.x*7+p.z*5)+0.06f*Mathf.Cos(p.y*9-p.x*4);
        return Vector3.Scale(p,new Vector3(0.69f,0.61f,0.65f))*irregular;
    }
    private static void Add(Vector3 a,Vector3 b,Vector3 c,int face,List<Vector3> vertices,List<int>[] groups)
    {
        int first=vertices.Count;vertices.Add(Shape(a));vertices.Add(Shape(b));vertices.Add(Shape(c));
        int material=face%7==0 ? 2 : face%3==0 ? 1 : 0;
        groups[material].Add(first);groups[material].Add(first+1);groups[material].Add(first+2);
    }
    public static GameObject CreateVisual(Transform parent,Mesh mesh=null,Material[] stoneMaterials=null)
    {
        if(mesh==null) { if(cached==null)cached=BuildMesh();mesh=cached; }
        if(stoneMaterials==null)
        {
            if(materials==null)
            {
                materials=new Material[3];Color[] colors={new Color(0.29f,0.33f,0.36f),new Color(0.43f,0.46f,0.46f),new Color(0.21f,0.25f,0.28f)};
                for(int i=0;i<3;i++) { materials[i]=new Material(Shader.Find("Universal Render Pipeline/Lit"));materials[i].SetColor("_BaseColor",colors[i]);materials[i].SetFloat("_Smoothness",0.08f); }
            }
            stoneMaterials=materials;
        }
        var root=new GameObject("Fractured stone");root.transform.SetParent(parent,false);
        root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterials=stoneMaterials;
        // Embedded irregular shards reinforce the silhouette without extra gameplay colliders.
        for(int i=0;i<4;i++)
        {
            var chip=new GameObject("Mineral ridge "+(i+1));chip.transform.SetParent(root.transform,false);
            float a=i*2.399f;chip.transform.localPosition=new Vector3(Mathf.Cos(a)*0.49f,0.15f+0.12f*Mathf.Sin(a),Mathf.Sin(a)*0.46f);
            chip.transform.localScale=new Vector3(0.24f,0.33f,0.29f);chip.transform.localRotation=Quaternion.Euler(i*31,i*77,i*23);
            chip.AddComponent<MeshFilter>().sharedMesh=mesh;chip.AddComponent<MeshRenderer>().sharedMaterials=stoneMaterials;
        }
        return root;
    }
}
