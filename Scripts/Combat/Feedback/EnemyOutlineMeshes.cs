using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EnemyOutlineMeshes : ScriptableObject
{
    [Serializable] public sealed class Entry { public Mesh source, contour; }
    public Entry[] entries = Array.Empty<Entry>();
    Dictionary<Mesh,Mesh> lookup;
    public Mesh Find(Mesh original)
    {
        if (lookup == null) { lookup = new Dictionary<Mesh,Mesh>(); foreach(var entry in entries)if(entry.source!=null&&entry.contour!=null)lookup[entry.source]=entry.contour; }
        return lookup.TryGetValue(original,out var result) ? result : original;
    }
}
