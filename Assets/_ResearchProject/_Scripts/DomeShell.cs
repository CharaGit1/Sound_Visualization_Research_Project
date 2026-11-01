using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DomeShell : MonoBehaviour
{
    public Instantiate _dome;          // drag your dome object here
    public float _margin = 5f;         // gap between the cylinders and the shell's inner face
    public float _thickness = 3f;      // wall thickness
    public int _segments = 64;         // around
    public int _rings = 32;            // rim to top

    void Start()
    {
        float rIn = _dome._radius + _margin;
        float rOut = rIn + _thickness;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        AddSurface(verts, uvs, tris, rIn, true);     // inner face, visible from inside
        AddSurface(verts, uvs, tris, rOut, false);   // outer face, visible from outside
        AddRim(verts, uvs, tris, rIn, rOut);         // closes the bottom edge

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        GetComponent<MeshFilter>().mesh = mesh;
    }

    void AddSurface(List<Vector3> verts, List<Vector2> uvs, List<int> tris, float radius, bool inward)
    {
        int start = verts.Count;
        int cols = _segments + 1;

        for (int r = 0; r <= _rings; r++)
        {
            float elev = (Mathf.PI / 2f) * r / _rings;      // 0 = rim, 90° = top
            for (int c = 0; c <= _segments; c++)
            {
                float theta = 2f * Mathf.PI * c / _segments;
                verts.Add(new Vector3(
                    Mathf.Cos(elev) * Mathf.Cos(theta),
                    Mathf.Sin(elev),
                    Mathf.Cos(elev) * Mathf.Sin(theta)) * radius);
                uvs.Add(new Vector2((float)c / _segments, (float)r / _rings));
            }
        }

        for (int r = 0; r < _rings; r++)
        {
            for (int c = 0; c < _segments; c++)
            {
                int a = start + r * cols + c;
                int b = a + 1;
                int c2 = a + cols;
                int d = c2 + 1;

                if (inward)
                {
                    tris.Add(a); tris.Add(b); tris.Add(c2);
                    tris.Add(b); tris.Add(d); tris.Add(c2);
                }
                else
                {
                    tris.Add(a); tris.Add(c2); tris.Add(b);
                    tris.Add(b); tris.Add(c2); tris.Add(d);
                }
            }
        }
    }

    void AddRim(List<Vector3> verts, List<Vector2> uvs, List<int> tris, float rIn, float rOut)
    {
        int start = verts.Count;

        for (int c = 0; c <= _segments; c++)
        {
            float theta = 2f * Mathf.PI * c / _segments;
            Vector3 d = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
            verts.Add(d * rOut);   // even index: outer
            verts.Add(d * rIn);    // odd index: inner
            uvs.Add(new Vector2((float)c / _segments, 0f));
            uvs.Add(new Vector2((float)c / _segments, 1f));
        }

        for (int c = 0; c < _segments; c++)
        {
            int o0 = start + c * 2;
            int i0 = o0 + 1;
            int o1 = o0 + 2;
            int i1 = o0 + 3;

            tris.Add(o0); tris.Add(o1); tris.Add(i0);
            tris.Add(o1); tris.Add(i1); tris.Add(i0);
        }
    }
}