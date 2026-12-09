using System.Collections.Generic;
using UnityEngine;

// Proseduraalinen puolipallo. Lisää tyhjään GameObjectiin; MeshFilter ja MeshRenderer tulevat automaattisesti.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Hemisphere : MonoBehaviour
{
    public float radius = 1f;
    [Range(3, 128)] public int segments = 32;  // jako ympäri
    [Range(1, 64)] public int rings = 16;      // jako päiväntasaajalta huipulle
    public bool bottomCap = true;              // umpinainen pohja
    public bool facesInward = false;           // näkyy sisältä päin (kupoli, jonka sisällä ollaan)
    public bool addCollider = false;

    void Awake() => Build();
    void OnValidate() => Build();

    public void Build()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float flip = facesInward ? -1f : 1f;

        // Kuori
        for (int r = 0; r <= rings; r++)
        {
            float phi = Mathf.PI * 0.5f * r / rings;   // 0 = päiväntasaaja, 90° = huippu
            float y = Mathf.Sin(phi), ringR = Mathf.Cos(phi);
            for (int s = 0; s <= segments; s++)
            {
                float th = 2f * Mathf.PI * s / segments;
                var n = new Vector3(Mathf.Cos(th) * ringR, y, Mathf.Sin(th) * ringR);
                verts.Add(n * radius);
                norms.Add(n * flip);
                uvs.Add(new Vector2((float)s / segments, (float)r / rings));
            }
        }
        int row = segments + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * row + s, b = a + row;
                AddTri(tris, a, b, a + 1, facesInward);
                AddTri(tris, a + 1, b, b + 1, facesInward);
            }

        // Pohja
        if (bottomCap)
        {
            int c = verts.Count;
            verts.Add(Vector3.zero); norms.Add(Vector3.down * flip); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s <= segments; s++)
            {
                float th = 2f * Mathf.PI * s / segments;
                var p = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                verts.Add(p * radius); norms.Add(Vector3.down * flip);
                uvs.Add(new Vector2(0.5f + p.x * 0.5f, 0.5f + p.z * 0.5f));
            }
            for (int s = 0; s < segments; s++)
                AddTri(tris, c, c + 1 + s, c + 2 + s, facesInward);
        }

        var mesh = new Mesh { name = "Hemisphere" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        if (addCollider)
        {
            var col = GetComponent<MeshCollider>();
            if (col == null && Application.isPlaying) col = gameObject.AddComponent<MeshCollider>();
            if (col != null) col.sharedMesh = mesh;
        }
    }

    static void AddTri(List<int> t, int a, int b, int c, bool reverse)
    {
        if (reverse) { t.Add(a); t.Add(c); t.Add(b); }
        else { t.Add(a); t.Add(b); t.Add(c); }
    }
}
