using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.VisualScripting;
using UnityEngine;
using static UnityEditor.Searcher.SearcherWindow.Alignment;

public class ConvexHullTest
{
    ConvexVertex[] Vertices;
    public ConvexHullTest(ConvexVertex[] vertices) 
    {
        Vertices = vertices;
        var hull = new QuickHull(vertices);
        var convexHull = hull.GetConvexHull().Points;
        UnityEngine.Debug.Log(Vertices.Length + " " + convexHull.Length);
    }

    public ConvexHullTest(int numberOfVertices)
    {
        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();

        Vertices = new ConvexVertex[numberOfVertices];
        for (int i = 0; i <  numberOfVertices; i++) 
        {
            var onUnit = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized;
            Vertices[i] = new ConvexVertex(onUnit);
        }
        //UnityEngine.Debug.Log("random vertices time: " + stopwatch.Elapsed.TotalMilliseconds + " ms ");
        var hull = new QuickHull(Vertices);
        var convexHull = hull.GetConvexHull().Points;
        UnityEngine.Debug.Log(Vertices.Length + " " + convexHull.Length);

    }
}

public class HyperSphereGenerationTest
{
    List<float> times;
    List<int> verticesNum;
    List<int> edgeNum;
    List<float> averageDistances;
    List<float> minDistances;
    List<float> maxDistances;
    
    public HyperSphereGenerationTest(int minVertices, int maxVertices, int step)
    {
        Stopwatch stopwatch = new Stopwatch();
        times = new List<float>();
        verticesNum = new List<int>();
        edgeNum = new List<int>();
        averageDistances = new List<float>();
        maxDistances = new List<float>();
        minDistances = new List<float>();

        for (int i = minVertices; i <= maxVertices; i += step)
        {
            stopwatch.Restart();
            var mesh = ScriptableObject.CreateInstance<Mesh4D>();
            var averageDistance = HyperShapes.CreateSphere4(mesh, Vector4.zero, i);
            times.Add(stopwatch.ElapsedMilliseconds);
            verticesNum.Add(mesh.edges.Length);
            edgeNum.Add(mesh.initialVertices.Length);
            averageDistances.Add(averageDistance);
            maxDistances.Add(mesh.GetMaxEdge());
            minDistances.Add(mesh.GetMinEdge());
        }
        UnityEngine.Debug.Log(ToCsv());
    }



    public string ToCsv()
    {
        StringBuilder sb = new StringBuilder();

        for (int i = 0; i < verticesNum.Count; i++)
        {
            sb.Append(verticesNum[i].ToString(CultureInfo.InvariantCulture));
            if (i < verticesNum.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        for (int i = 0; i < averageDistances.Count; i++)
        {
            sb.Append(averageDistances[i].ToString(CultureInfo.InvariantCulture));
            if (i < averageDistances.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        for (int i = 0; i < edgeNum.Count; i++)
        {
            sb.Append(edgeNum[i].ToString(CultureInfo.InvariantCulture));
            if (i < edgeNum.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();


        for (int i = 0; i < minDistances.Count; i++)
        {
            sb.Append(minDistances[i].ToString(CultureInfo.InvariantCulture));
            if (i < minDistances.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        for (int i = 0; i < maxDistances.Count; i++)
        {
            sb.Append(maxDistances[i].ToString(CultureInfo.InvariantCulture));
            if (i < maxDistances.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        for (int i = 0; i < times.Count; i++)
        {
            sb.Append(times[i].ToString(CultureInfo.InvariantCulture));
            if (i < times.Count - 1)
            {
                sb.Append(", ");
            }
        }
        return sb.ToString();
    }
}
