using System;
using System.Collections.Generic;
using UnityEngine;
using MIConvexHull;
using System.Linq;
using System.Diagnostics;

public class ConvexVertex : IVertex
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConvexVertex"/> class.
    /// </summary>
    /// <param name="location">The location.</param>
    public ConvexVertex(double[] location)
    {
        Position = location;
    }

    public ConvexVertex(Vector3 location)
    {
        double[] position = { location.x, location.y, location.z };
        Position = position;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConvexVertex"/> class.
    /// **** You must have a constructor that takes 0 arguments for 
    /// **** both the IVertexConvHull and IFaceConvHull inherited
    /// **** classes! ******
    /// </summary>
    public ConvexVertex() { }

    /// <summary>
    /// Gets or sets the coordinates.
    /// </summary>
    /// <value>The coordinates.</value>
    public double[] Position { get; set; }

    public static implicit operator ConvexVertex(Vector4 v)
    {
        double[] location = { v.x, v.y, v.z };
        return new ConvexVertex(location);
    }

    public static implicit operator Vector3(ConvexVertex v)
    {
        return new Vector3((float)v.Position[0], (float)v.Position[1], (float)v.Position[2]);
    }
}

//public class Face : ConvexFace<ConvexVertex, Face> { }
public class Face
{
    /// <summary>
    /// Adjacency. Array of length "dimension".
    /// If F = Adjacency[i] then the vertices shared with F are Vertices[j] where j != i.
    /// In the context of triangulation, can be null (indicates the cell is at boundary).
    /// </summary>
    /// <value>The adjacency.</value>
    public Face[] Adjacency { get; set; }

    /// <summary>
    /// The vertices stored in clockwise order for dimensions 2 - 4, in higher dimensions the order is arbitrary.
    /// Unless I accidentally switch some index somewhere in which case the order is CCW. Either way, it is consistent.
    /// 3D Normal = (V[1] - V[0]) x (V[2] - V[1]).
    /// </summary>
    /// <value>The vertices.</value>
    public ConvexVertex[] Vertices { get; set; }

    /// <summary>
    /// The normal vector of the face. Null if used in triangulation.
    /// </summary>
    /// <value>The normal.</value>
    public double[] Normal { get; set; }
}

public class Mesh4D : ScriptableObject
{
    public PerformanceMonitor.HullData hullData;
    public Vector4[] initialVertices;
    public Vector4[] transformedVertices;
    public Edge[] edges;
    public float intersectionTime;
    public float hullTime;
    public float meshTime;

    [Serializable]
    public struct Edge
    {
        public int Index0;
        public int Index1;
        public Edge(int index0, int index1)
        {
            Index0 = index0;
            Index1 = index1;
        }
        
    }
    public float EdgeLength(Edge edge)
    {
        return Vector4.Distance(initialVertices[edge.Index0], initialVertices[edge.Index1]);
    }

    public float GetMaxEdge()
    {
        if (edges.Length == 0)
            return 0;
        return edges.Max(e => EdgeLength(e));
    }

    public float GetMinEdge()
    {
        if (edges.Length == 0)
            return 0;
        return edges.Min(e => EdgeLength(e));
    }

    private int Intersection(List<Vector4> list, Vector4 v0, Vector4 v1)
    {
        // Both points are 3D ==> the entire segment lies in the 3D space
        if (v1.w == 0 && v0.w == 0)
        {
            list.Add(v0);
            list.Add(v1);
            return 2;
        }

        // Both w coordinates are equal
        // If they are both 0 ==> the entire line is in the 3D space (already tested)
        // If they are not 0 ==> the entire line is outside the 3D space
        if (v1.w - v0.w == 0)
            return 0;

        // Time of intersection
        float t = -v0.w / (v1.w - v0.w);

        // No intersection
        if (t < 0 || t > 1)
            return 0;

        // One intersection
        Vector4 x = v0 + (v1 - v0) * t;
        list.Add(x);
        return 1;
    }

    public Mesh GetIntersectionMesh()
    {
        // Calculates the intersections
        Stopwatch s = new Stopwatch();
        s.Start();
        List<Vector4> intersectionVertices = new List<Vector4>();
        foreach (Edge edge in edges)
            Intersection(intersectionVertices, transformedVertices[edge.Index0], transformedVertices[edge.Index1]);
        intersectionTime = (s.ElapsedMilliseconds);
        //var uniqueVertices = vertices.Distinct().ToList();

        // Not enough intersection points!
        if (intersectionVertices.Count < 3)
            return null;

        // Creates and returns the mesh
        return CreateMesh(intersectionVertices);
    }

    Mesh CreateMesh(List<Vector4> vertex4)
    {
        // Vertex <- Vector4
        Stopwatch s = new Stopwatch();
        s.Start();
        ConvexVertex[] convexVertices = new ConvexVertex[vertex4.Count];
        for (int i = 0; i < convexVertices.Length; i++)
            convexVertices[i] = vertex4[i];

        // Creates the convex null
        //var result = ConvexHull.Create<ConvexVertex, Face>(convexVertices).Result;

        if(convexVertices.Length <= 3) return null;

        var hullAlgorithm = new QuickHull(convexVertices);
        var convexHull = hullAlgorithm.GetConvexHull();
        hullData = convexHull.hullData;
        hullTime = (s.ElapsedMilliseconds);
        s.Restart();
        // Mesh 3D
        Vector3[] vertices3 = new Vector3[convexHull.Faces.Count() * 3];
        int[] triangles = new int[convexHull.Faces.Count() * 3];

        int v = 0;
        foreach (var face in convexHull.Faces)
        {
            vertices3[v] = face.Vertices[0];
            triangles[v] = v++;

            vertices3[v] = face.Vertices[1];
            triangles[v] = v++;

            vertices3[v] = face.Vertices[2];
            triangles[v] = v++;
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices3;
        mesh.triangles = triangles;

        mesh.RecalculateNormals();
        meshTime = s.ElapsedMilliseconds;
        return mesh;
    }
}