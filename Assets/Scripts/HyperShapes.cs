using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.Analytics;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using System.Linq;
using System.Reflection;


public class HyperShapes : MonoBehaviour
{
    #region Fields
    public enum ShapeType // your custom enumeration
    {
        Hypercube,
        RandomIcosphere,
        UniformIcosphere
    };
    [SerializeField] bool testHull = false;
    [SerializeField] bool testInitialisation = false;
    [SerializeField] private TextAsset testOutputFile;

    [Header("Instantiation")]
    [SerializeField] GameObject hyperShapePrefab;
    [SerializeField] private ShapeType shapeType = ShapeType.Hypercube;
    [SerializeField] private int numberOfVertices = 400;
    [SerializeField] Vector4 initialPosition;
    [SerializeField] Vector4 objectsPerRow;
    [SerializeField] float distanceBetweenShapes = 1.0f;

    [Header("Transformation")]
    [SerializeField] bool isOn;
    [SerializeField] bool triangleWave;
    [SerializeField] bool frameIndependent;
    [SerializeField] Vector4 positionPerSecond;
    [SerializeField] Euler4 rotationPerSecond;
    private PerformanceMonitor monitor;
    #endregion

    #region Icosphere
    public static Vector4 OnUnitSphere4()
    {
        return new Vector4
        (
            UnityEngine.Random.Range(-1f, +1f),
            UnityEngine.Random.Range(-1f, +1f),
            UnityEngine.Random.Range(-1f, +1f),
            UnityEngine.Random.Range(-1f, +1f)
        ).normalized;
    }

    public static float CreateSphere4(Mesh4D mesh, Vector4 center, int numberOfPoints)
    {
        Vector4[] vertices = new Vector4[numberOfPoints];
        List<Mesh4D.Edge> edges = new List<Mesh4D.Edge>();
        float totalDistance = 0f;
        for(int i = 0; i < numberOfPoints; i++)
        {
            Vector4 v = OnUnitSphere4() / 2f + center;
            vertices[i] = v;
        }
        double num = numberOfPoints;
        double threshold = 1/ Math.Log(num, 3);
        for (int i = 0; i < numberOfPoints; i++)
        {
            for(int j = i + 1; j < numberOfPoints; j++)
            {
                var distance = Vector4.Distance(vertices[i], vertices[j]);
                totalDistance += distance;
                if (distance < threshold)
                {
                    Mesh4D.Edge edge = new Mesh4D.Edge(i, j);
                    edges.Add(edge);
                }
            }
        }
        mesh.initialVertices = new Vector4[numberOfPoints];
        mesh.transformedVertices = new Vector4[numberOfPoints];
        Array.Copy(vertices, mesh.initialVertices, vertices.Length);
        mesh.transformedVertices = vertices;
        mesh.edges = edges.ToArray();
        return totalDistance / (numberOfPoints*numberOfPoints);
    }

    // Helper class to store distance and vertex together
    public class DistanceVertexPair
    {
        public float Distance { get; set; }
        public Vector3 Vertex { get; set; }

        public DistanceVertexPair(float distance, Vector3 vertex)
        {
            Distance = distance;
            Vertex = vertex;
        }
    }

    #endregion

    #region Hypercube
    public void CreateCube4(Mesh4D mesh,
    float x0, float x1,
    float y0, float y1,
    float z0, float z1,
    float w0, float w1)
    {
        Vector4[] vertices = new Vector4[8 * 2];
        Mesh4D.Edge[] edges = new Mesh4D.Edge[12 * 2 + 8];
        // w = 0
        // Face down 
        vertices[0] = new Vector4(x0, y0, z0, w0);
        vertices[1] = new Vector4(x1, y0, z0, w0);
        edges[0] = new Mesh4D.Edge(0, 1);
        vertices[2] = new Vector4(x0, y0, z1, w0);
        vertices[3] = new Vector4(x1, y0, z1, w0);
        edges[1] = new Mesh4D.Edge(2, 3);
        edges[2] = new Mesh4D.Edge(0, 2);
        edges[3] = new Mesh4D.Edge(1, 3);
        // Face up
        vertices[4] = new Vector4(x0, y1, z0, w0);
        vertices[5] = new Vector4(x1, y1, z0, w0);
        edges[4] = new Mesh4D.Edge(4, 5);
        vertices[6] = new Vector4(x0, y1, z1, w0);
        vertices[7] = new Vector4(x1, y1, z1, w0);
        edges[5] = new Mesh4D.Edge(6, 7);
        edges[6] = new Mesh4D.Edge(4, 6);
        edges[7] = new Mesh4D.Edge(5, 7);
        // Connects the two faces
        edges[8] = new Mesh4D.Edge(0, 4);
        edges[9] = new Mesh4D.Edge(1, 5);
        edges[10] = new Mesh4D.Edge(2, 6);
        edges[11] = new Mesh4D.Edge(3, 7);
        // w = 0
        // Face down
        vertices[0 + 8] = new Vector4(x0, y0, z0, w1);
        vertices[1 + 8] = new Vector4(x1, y0, z0, w1);
        edges[0 + 12] = new Mesh4D.Edge(0 + 8, 1 + 8);
        vertices[2 + 8] = new Vector4(x0, y0, z1, w1);
        vertices[3 + 8] = new Vector4(x1, y0, z1, w1);
        edges[1 + 12] = new Mesh4D.Edge(2 + 8, 3 + 8);
        edges[2 + 12] = new Mesh4D.Edge(0 + 8, 2 + 8);
        edges[3 + 12] = new Mesh4D.Edge(1 + 8, 3 + 8);
        // Face up
        vertices[4 + 8] = new Vector4(x0, y1, z0, w1);
        vertices[5 + 8] = new Vector4(x1, y1, z0, w1);
        edges[4 + 12] = new Mesh4D.Edge(4 + 8, 5 + 8);
        vertices[6 + 8] = new Vector4(x0, y1, z1, w1);
        vertices[7 + 8] = new Vector4(x1, y1, z1, w1);
        edges[5 + 12] = new Mesh4D.Edge(6 + 8, 7 + 8);
        edges[6 + 12] = new Mesh4D.Edge(4 + 8, 6 + 8);
        edges[7 + 12] = new Mesh4D.Edge(5 + 8, 7 + 8);
        // Connects the two faces
        edges[8 + 12] = new Mesh4D.Edge(0 + 8, 4 + 8);
        edges[9 + 12] = new Mesh4D.Edge(1 + 8, 5 + 8);
        edges[10 + 12] = new Mesh4D.Edge(2 + 8, 6 + 8);
        edges[11 + 12] = new Mesh4D.Edge(3 + 8, 7 + 8);
        // Connects the two cubes
        edges[24] = new Mesh4D.Edge(0, 0 + 8);
        edges[25] = new Mesh4D.Edge(1, 1 + 8);
        edges[26] = new Mesh4D.Edge(2, 2 + 8);
        edges[27] = new Mesh4D.Edge(3, 3 + 8);
        edges[28] = new Mesh4D.Edge(4, 4 + 8);
        edges[29] = new Mesh4D.Edge(5, 5 + 8);
        edges[30] = new Mesh4D.Edge(6, 6 + 8);
        edges[31] = new Mesh4D.Edge(7, 7 + 8);
        // Copies the new geometry
        mesh.initialVertices = new Vector4[16];
        mesh.transformedVertices = new Vector4[16];
        Array.Copy(vertices, mesh.initialVertices, vertices.Length);
        mesh.transformedVertices = vertices;
        mesh.edges = edges;
    }
    #endregion

    // Start is called before the first frame update
    void Start()
    {
        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();
        if(testHull) { return; }
        if(testInitialisation)
        {
            var filePath = AssetDatabase.GetAssetPath(testOutputFile);
            var test = new HyperSphereGenerationTest(100, 1000, 100);
            var outputString = test.ToCsv();
            //UnityEngine.Debug.Log()
            File.WriteAllText(filePath, outputString);
            return;
        }
        monitor = GetComponent<PerformanceMonitor>();
        var parentCenter = new Vector4(
            initialPosition.x - 0.5f * objectsPerRow.x * distanceBetweenShapes + 0.5f,
            initialPosition.y - 0.5f * objectsPerRow.y * distanceBetweenShapes + 0.5f,
            initialPosition.z - 0.5f * objectsPerRow.z * distanceBetweenShapes + 0.5f,
            initialPosition.w - 0.5f * objectsPerRow.w * distanceBetweenShapes + 0.5f
        );
        for(int x = 0; x < objectsPerRow.x; x++)
        {
            for(int y = 0; y < objectsPerRow.y; y++)
            {
                for(int z = 0; z < objectsPerRow.z; z++)
                {
                    for(int w = 0; w < objectsPerRow.w; w++)
                    {
                        GameObject hyperShape = Instantiate(hyperShapePrefab);
                        hyperShape.transform.parent = transform;
                        var mesh = ScriptableObject.CreateInstance<Mesh4D>();
                        var objectCenter = new Vector4(
                            parentCenter.x + distanceBetweenShapes * x,
                            parentCenter.y + distanceBetweenShapes * y,
                            parentCenter.z + distanceBetweenShapes * z,
                            parentCenter.w + distanceBetweenShapes * w
                        );
                        if (shapeType == ShapeType.Hypercube)
                        { 
                            CreateCube4(mesh,
                                        objectCenter.x - 0.5f, objectCenter.x + 0.5f,
                                        objectCenter.y - 0.5f, objectCenter.y + 0.5f,
                                        objectCenter.z - 0.5f, objectCenter.z + 0.5f,
                                        objectCenter.w - 0.5f, objectCenter.w + 0.5f);
                        }
                        else if (shapeType == ShapeType.RandomIcosphere)
                        {
                            CreateSphere4(mesh, objectCenter, numberOfVertices);
                        }
                        else if (shapeType == ShapeType.UniformIcosphere)
                        { }

                        monitor.RegisterObject(hyperShape.GetInstanceID(), mesh.initialVertices.Length, mesh.edges.Length);
                        hyperShape.GetComponent<Transform4D>().mesh4D = mesh;
                    }
                }
            }
        }
        UnityEngine.Debug.Log("init shape time: " + stopwatch.Elapsed.TotalMilliseconds + " ms ");
    }

    float Triangle(float minLevel, float maxLevel, float period, float phase, float t)
    {
        float pos = Mathf.Repeat(t - phase, period) / period;
        if (pos < .5f)
        {
            return Mathf.Lerp(minLevel, maxLevel, pos * 2f);
        }
        else
        {
            return Mathf.Lerp(maxLevel, minLevel, (pos - .5f) * 2f);
        }
    }

    private void Update()
    {
        if(testHull)
        {
            var test = new ConvexHullTest(numberOfVertices);
        }
        if (testInitialisation) { return; }
        if (!isOn) return;
        float increment = frameIndependent ? Time.time : Time.frameCount / 60f;
        float time = triangleWave ? Triangle(0f, 1f, 1f, 1f, increment) : increment;

        //UnityEngine.Debug.Log(Time.deltaTime);
        foreach (Transform4D transform4D in GetComponentsInChildren<Transform4D>())
        {
            transform4D.position = new Vector4(
                time * positionPerSecond.x,
                time * positionPerSecond.y,
                time * positionPerSecond.z,
                time * positionPerSecond.w);

            transform4D.rotation = new Euler4(
                time * rotationPerSecond.XY,
                time * rotationPerSecond.YZ,
                time * rotationPerSecond.XZ,
                time * rotationPerSecond.XW,
                time * rotationPerSecond.YW,
                time * rotationPerSecond.YZ);
        }
    }
}
