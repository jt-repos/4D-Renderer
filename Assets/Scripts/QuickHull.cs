using MIConvexHull;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using static PerformanceMonitor;

public class QuickHull
{
    #region Fields and Constructors
    public struct ConvexHull
    {
        public ConvexVertex[] Points { get; internal set; }
        public Face[] Faces { get; internal set; }
        public HullData hullData { get; internal set; }

    }

    private HullData hullData;

    /// <summary>
    /// Corresponds to the dimension of the data.
    /// </summary>
    internal readonly int NumOfDimensions;

    /// <summary>
    /// Explained in ConvexHullComputationConfig.
    /// </summary>
    private readonly double PlaneDistanceTolerance;

    /*
     * Representation of the input vertices.
     * 
     * - In the algorithm, a vertex is represented by its index in the Vertices array.
     *   This makes the algorithm a lot faster (up to 30%) than using object reference everywhere.
     * - Positions are stored as a single array of values. Coordinates for vertex with index i
     *   are stored at indices <i * Dimension, (i + 1) * Dimension)
     * - VertexMarks are used by the algorithm to help identify a set of vertices that is "above" (or "beyond") 
     *   a specific face.
     */
    /// <summary>
    /// The vertices
    /// </summary>
    private readonly ConvexVertex[] Vertices;

    /// <summary>
    /// The positions
    /// </summary>
    private double[] Positions;
    /// <summary>
    /// The vertex marks
    /// </summary>
    private readonly bool[] VertexVisited;

    private readonly int NumberOfVertices;

    /*
     * The triangulation faces are represented in a single pool for objects that are being reused.
     * This allows for represent the faces as integers and significantly speeds up many computations.
     * - AffectedFaceFlags are used to mark affected faces/
     */
    /// <summary>
    /// The face pool
    /// </summary>
    internal ConvexFaceInternal[] FacePool;
    /// <summary>
    /// The affected face flags
    /// </summary>
    internal bool[] AffectedFaceFlags;
    /// <summary>
    /// Used to track the size of the current hull in the Update/RollbackCenter functions.
    /// </summary>
    private int ConvexHullSize;

    /// <summary>
    /// A list of faces that that are not a part of the final convex hull and still need to be processed.
    /// </summary>
    private readonly FaceList UnprocessedFaces;

    /// <summary>
    /// A list of faces that form the convex hull.
    /// </summary>
    private readonly IndexBuffer ConvexFaces;

    /// <summary>
    /// The vertex that is currently being processed.
    /// </summary>
    private int CurrentVertex;

    /// <summary>
    /// A helper variable to determine the furthest vertex for a particular convex face.
    /// </summary>
    private double MaxDistance;

    /// <summary>
    /// A helper variable to help determine the index of the vertex that is furthest from the face that is currently being
    /// processed.
    /// </summary>
    private int FurthestVertex;

    /// <summary>
    /// The centroid of the currently computed hull.
    /// </summary>
    private readonly double[] Center;

    /*
     * Helper arrays to store faces for adjacency update.
     * This is just to prevent unnecessary allocations.
     */
    /// <summary>
    /// The update buffer
    /// </summary>
    private readonly int[] UpdateBuffer;
    /// <summary>
    /// The update indices
    /// </summary>
    private readonly int[] UpdateIndices;

    /// <summary>
    /// Used to determine which faces need to be updated at each step of the algorithm.
    /// </summary>
    private readonly IndexBuffer TraverseStack;

    /// <summary>
    /// Used for VerticesBeyond for faces that are on the convex hull.
    /// </summary>
    private readonly IndexBuffer EmptyBuffer;

    /// <summary>
    /// Used to determine which vertices are "above" (or "beyond") a face
    /// </summary>
    private IndexBuffer BeyondBuffer;

    /// <summary>
    /// Stores faces that are visible from the current vertex.
    /// </summary>
    private readonly IndexBuffer AffectedFaceBuffer;

    /// <summary>
    /// Stores faces that form a "cone" created by adding new vertex.
    /// </summary>
    private readonly SimpleList<DeferredFace> ConeFaceBuffer;

    /// <summary>
    /// Stores a list of "singular" (or "generate", "planar", etc.) vertices that cannot be part of the hull.
    /// </summary>
    private readonly HashSet<int> SingularVertices;

    /// <summary>
    /// The connector table helps to determine the adjacency of convex faces.
    /// Hashing is used instead of pairwise comparison. This significantly speeds up the computations,
    /// especially for higher dimensions.
    /// </summary>
    private readonly ConnectorList[] ConnectorTable;

    /// <summary>
    /// Manages the memory allocations and storage of unused objects.
    /// Saves the garbage collector a lot of work.
    /// </summary>
    private readonly QuickHullManager ObjectManager;

    /// <summary>
    /// Helper class for handling math related stuff.
    /// </summary>
    private readonly MathHelper mathHelper;
    private readonly List<int>[] boundingBoxPoints;
    private int leastExtremeDimension;
    private readonly double[] minima;
    private readonly double[] maxima;
    private ComputeShader computeShader;

    internal QuickHull(ConvexVertex[] vertices)
    {
        Vertices = vertices;
        NumberOfVertices = vertices.Length;
        NumOfDimensions = 3;
        if (NumberOfVertices <= NumOfDimensions)
            throw new ArgumentException("There are too few vertices (m) for the n-dimensional space. (m must be greater " +
                "than the n, but m is " + NumberOfVertices + " and n is " + NumOfDimensions);
        PlaneDistanceTolerance = 1e-10;
        UnprocessedFaces = new FaceList();
        ConvexFaces = new IndexBuffer();

        FacePool = new ConvexFaceInternal[(NumOfDimensions + 1) * 10]; // must be initialized before object manager
        AffectedFaceFlags = new bool[(NumOfDimensions + 1) * 10];
        ObjectManager = new QuickHullManager(this);

        Center = new double[NumOfDimensions];
        TraverseStack = new IndexBuffer();
        UpdateBuffer = new int[NumOfDimensions];
        UpdateIndices = new int[NumOfDimensions];
        EmptyBuffer = new IndexBuffer();
        AffectedFaceBuffer = new IndexBuffer();
        ConeFaceBuffer = new SimpleList<DeferredFace>();
        SingularVertices = new HashSet<int>();
        BeyondBuffer = new IndexBuffer();

        ConnectorTable = new ConnectorList[Constants.ConnectorTableSize];
        for (var i = 0; i < Constants.ConnectorTableSize; i++) ConnectorTable[i] = new ConnectorList();

        VertexVisited = new bool[NumberOfVertices];
        Positions = new double[NumberOfVertices * NumOfDimensions];
        boundingBoxPoints = new List<int>[NumOfDimensions];
        minima = new double[NumOfDimensions];
        maxima = new double[NumOfDimensions];
        mathHelper = new MathHelper(NumOfDimensions, Positions);
        computeShader = Resources.Load<ComputeShader>("BoundingBox");
    }
    #endregion

    public ConvexHull GetConvexHull()
    {
        hullData = new HullData();

        // accessing a 1D array is quicker than a jagged array, so the first step is to make this array
        SerializeVerticesToPositions();
        // next the bounding box extremes are found. This is used to shift, scale and find the starting simplex.
        
        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();

        FindBoundingBoxPointsParallel();

        //UnityEngine.Debug.Log("Parallel time: " + stopwatch.Elapsed.TotalMilliseconds + " ms");
        stopwatch.Restart();

        //do this on compute shader
        FindBoundingBoxPoints();

        // the positions are shifted to avoid divide by zero problems
        ShiftAndScalePositions();
        
        // Find the (dimension+1) initial points and create the simplexes.
        CreateInitialSimplex();
        //UnityEngine.Debug.Log("Serial time: " + stopwatch.Elapsed.TotalMilliseconds + " ms");

        hullData.initTime = stopwatch.Elapsed.TotalMilliseconds;
        //UnityEngine.Debug.Log("Init time: " + stopwatch.Elapsed.TotalMilliseconds + " ms");

        // Now, the main loop. These initial faces of a simplex are replaced and expanded 
        // outwards to make the convex hull and faces.
        int loopCount = 0;
        stopwatch.Restart();
        while (UnprocessedFaces.First != null)
        {
            loopCount++;

            var currentFace = UnprocessedFaces.First;
            CurrentVertex = currentFace.FurthestVertex;
            UpdateCenter();

            // The affected faces get tagged
            TagAffectedFaces(currentFace);


            // Create the cone from the currentVertex and the affected faces horizon.
            var a = !SingularVertices.Contains(CurrentVertex);
            var b = CreateCone();
            if (a && b) CommitCone();
            else HandleSingular();
            //UnityEngine.Debug.Log("Commit cone time: " + stopwatch.Elapsed.TotalMilliseconds + " ms");

            // Need to reset the tags
            var count = AffectedFaceBuffer.Count;
            for (var i = 0; i < count; i++) AffectedFaceFlags[AffectedFaceBuffer[i]] = false;
        }
        //time this entire loop and initialization
        hullData.updateTime = stopwatch.Elapsed.TotalMilliseconds;
        hullData.loopCount = loopCount;
        //UnityEngine.Debug.Log("total loop time: " + stopwatch.Elapsed.TotalMilliseconds + " ms, took " + loopCount + " loops");

        return new ConvexHull
        {
            Points = GetHullVertices(Vertices),
            Faces = GetConvexFaces(),
            hullData = GetHullData()
        };
    }
    
    public HullData GetHullData()
    {
        return hullData;
    }

    #region Initialisation
    /// <summary>
    /// Serializes the vertices into the 1D array, Positions. The 1D array has much quicker access in C#.
    /// </summary>
    private void SerializeVerticesToPositions()
    {
        var index = 0;
        foreach (var v in Vertices)
        {
            for (var i = 0; i < NumOfDimensions; i++)
                Positions[index++] = v.Position[i];
        }
    }


    struct PositionBuffer
    {
        double value;
        int vertexIndex;
    };

    private void FindBoundingBoxPointsParallel()
    {
        Stopwatch s = new Stopwatch();
        s.Start();
        leastExtremeDimension = 0;
        int positionsLength = NumOfDimensions * NumberOfVertices;
        int kernel = computeShader.FindKernel("FindBoundingBox");
        ComputeBuffer positionsBuffer = new ComputeBuffer(positionsLength, sizeof(double));
        ComputeBuffer resultsBuffer = new ComputeBuffer(4, sizeof(double));
        ComputeBuffer positionsMinBuffer = new ComputeBuffer(positionsLength, 16);
        ComputeBuffer positionsMaxBuffer = new ComputeBuffer(positionsLength, 16);


        positionsBuffer.SetData(Positions);
        computeShader.SetInt("positionCount", positionsLength);
        computeShader.SetBuffer(kernel, "positions", positionsBuffer);
        computeShader.SetBuffer(kernel, "positionsMin", positionsMinBuffer);
        computeShader.SetBuffer(kernel, "positionsMax", positionsMaxBuffer);
        computeShader.SetBuffer(kernel, "results", resultsBuffer);


        Stopwatch stopwatch = new Stopwatch();
        for (var dimension = 0; dimension < NumOfDimensions; dimension++)
        {

            double[] results = new double[4];
            //PositionBuffer[] positions = new PositionBuffer[positionsLength];

            computeShader.SetInt("dimension", dimension);
            computeShader.SetInt("setupPhase", 1);


            computeShader.Dispatch(kernel, 256, 1, 1);
            computeShader.SetInt("setupPhase", 0);
            //positionsMinBuffer.GetData(positions);

            for (int offset = 1; offset < NumberOfVertices; offset <<= 1)
            {
                computeShader.SetInt("offset", offset);
                computeShader.Dispatch(kernel, 256, 1, 1);
            }
            //UnityEngine.Debug.Log(resultsBuffer);
            //s.Restart();
            //while (s.Elapsed.TotalMilliseconds < 1000)
            //{
            //    continue;
            //}
            stopwatch.Start();
            resultsBuffer.GetData(results); //get data takes 99.9999% of the time
            stopwatch.Stop();

            minima[dimension] = results[0];
            maxima[dimension] = results[1];
            boundingBoxPoints[dimension] = new List<int>{ (int)results[2], (int)results[3] };
        }

        positionsBuffer.Release();
        positionsMinBuffer.Release();
        resultsBuffer.Release();
        positionsMaxBuffer.Release();
        //UnityEngine.Debug.Log("Parallel time (no get data): " + (s.Elapsed.TotalMilliseconds - stopwatch.Elapsed.TotalMilliseconds) + " ms ");
        //UnityEngine.Debug.Log("get data time: " + stopwatch.Elapsed.TotalMilliseconds + " ms ");
    }


    /// <summary>
    /// Finds the bounding box points.
    /// </summary>
    private void FindBoundingBoxPoints()
    {
        leastExtremeDimension = -1;
        var minNumExtremes = int.MaxValue;
        for (var dimension = 0; dimension < NumOfDimensions; dimension++)
        {
            var minIndices = new List<int>();
            var maxIndices = new List<int>();
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            for (var vIndex = 0; vIndex < NumberOfVertices; vIndex++)
            {

                var v = GetCoordinate(vIndex, dimension);
                var difference = min - v;
                if (difference >= PlaneDistanceTolerance)
                {
                    // you found a better
                    // solution than before, clear out the list and store new value
                    min = v;
                    minIndices.Clear();
                    minIndices.Add(vIndex);
                }
                else if (difference > 0)
                {
                    // you found a solution slightly better than before, clear out those that are no longer on the list and store new value
                    min = v;
                    minIndices.RemoveAll(index => min - GetCoordinate(index, dimension) > PlaneDistanceTolerance);
                    minIndices.Add(vIndex);
                }
                else if (difference > -PlaneDistanceTolerance)
                {
                    //same or almost as good as current limit, so store it
                    minIndices.Add(vIndex);
                }
                difference = v - max;
                if (difference >= PlaneDistanceTolerance)
                {
                    // you found a better solution than before, clear out the list and store new value
                    max = v;
                    maxIndices.Clear();
                    maxIndices.Add(vIndex);
                }
                else if (difference > 0)
                {
                    // you found a solution slightly better than before, clear out those that are no longer on the list and store new value
                    max = v;
                    maxIndices.RemoveAll(index => min - GetCoordinate(index, dimension) > PlaneDistanceTolerance);
                    maxIndices.Add(vIndex);
                }
                else if (difference > -PlaneDistanceTolerance)
                {
                    //same or almost as good as current limit, so store it
                    maxIndices.Add(vIndex);
                }
            }
            minima[dimension] = min;
            maxima[dimension] = max;
            minIndices.AddRange(maxIndices);
            if (minIndices.Count < minNumExtremes)
            {
                minNumExtremes = minIndices.Count;
                leastExtremeDimension = dimension;
            }
            boundingBoxPoints[dimension] = minIndices;
        }
    }

    private double GetCoordinate(int vIndex, int dimension)
    {
        return Positions[vIndex * NumOfDimensions + dimension];
    }

    /// <summary>
    /// Shifts and scales the Positions to avoid future errors. This does not alter the original data.
    /// </summary>
    private void ShiftAndScalePositions()
    {
        var positionsLength = Positions.Length;
        var shiftAmount = new double[NumOfDimensions];
        for (int i = 0; i < NumOfDimensions; i++)
            // now the entire model is shifted to all positive numbers...plus some more.
            // why? 
            // 1) to avoid dealing with a point at the origin {0,0,...,0} which causes problems 
            //    for future normal finding
            // 2) note that weird shift that is used (max - min - min). This is to avoid scaling
            //    issues. this shift means that the minima in a dimension will always be a positive
            //    number (no points at zero), and the minima [in a given dimension] will always be
            //    half of the maxima. 'Half' is much preferred to 'thousands of times'
            //    Think of the first term as the range (max - min), then the second term avoids cases
            //    where there are both positive and negative numbers.
            if (maxima[i] == minima[i]) shiftAmount[i] = 0.0;
            else shiftAmount[i] = (maxima[i] - minima[i]) - minima[i];
        for (int i = 0; i < positionsLength; i++)
            Positions[i] += shiftAmount[i % NumOfDimensions];
    }

    private void CreateInitialSimplexParallel()
    {

    }

    /// <summary>
    /// Find the (dimension+1) initial points and create the simplexes.
    /// Creates the initial simplex of n+1 vertices by using points from the bounding box.
    /// Special care is taken to ensure that the vertices chosen do not result in a degenerate shape
    /// where vertices are collinear (co-planar, etc). This would technically be resolved when additional
    /// vertices are checked in the main loop, but: 1) a degenerate simplex would not eliminate any other
    /// vertices (thus no savings there), 2) the creation of the face normal is prone to error.
    /// </summary>
    private void CreateInitialSimplex()
    {
        var initialPoints = FindInitialPoints();

        #region Create the first faces from (dimension + 1) vertices.

        var faces = new int[NumOfDimensions + 1];
        for (var i = 0; i < NumOfDimensions + 1; i++)
        {
            var vertices = new int[NumOfDimensions];
            for (int j = 0, k = 0; j <= NumOfDimensions; j++)
            {
                if (i != j) vertices[k++] = initialPoints[j];
            }
            var newFace = FacePool[ObjectManager.GetFace()];
            newFace.Vertices = vertices;
            Array.Sort(vertices);
            mathHelper.CalculateFacePlane(newFace, Center);
            faces[i] = newFace.Index;
        }
        // update the adjacency (check all pairs of faces)
        for (var i = 0; i < NumOfDimensions; i++)
            for (var j = i + 1; j < NumOfDimensions + 1; j++) UpdateAdjacency(FacePool[faces[i]], FacePool[faces[j]]);

        #endregion

        #region Init the vertex beyond buffers.

        foreach (var faceIndex in faces)
        {
            var face = FacePool[faceIndex];
            FindBeyondVertices(face);
            if (face.VerticesBeyond.Count == 0) ConvexFaces.Add(face.Index); // The face is on the hull
            else UnprocessedFaces.Add(face);
        }

        #endregion

        // Set all vertices to false (unvisited).
        foreach (var vertex in initialPoints) VertexVisited[vertex] = false;
    }



    /// <summary>
    /// Finds (dimension + 1) initial points.
    /// </summary>
    /// <returns>List&lt;System.Int32&gt;.</returns>
    /// <exception cref="System.ArgumentException">The input data is degenerate. It appears to exist in " + NumOfDimensions +
    ///                     " dimensions, but it is a " + (NumOfDimensions - 1) + " dimensional set (i.e. the point of collinear,"
    ///                     + " coplanar, or co-hyperplanar.)</exception>
    private List<int> FindInitialPoints()
    {
        var bigNumber = maxima.Sum() * NumOfDimensions * NumberOfVertices;
        // the first two points are taken from the dimension that had the fewest extremes
        // well, in most cases there will only be 2 in all dimensions: one min and one max
        // but a lot of engineering part shapes are nice and square and can have hundreds of 
        // parallel vertices at the extremes
        var vertex1 = boundingBoxPoints[leastExtremeDimension].First(); // these are min and max vertices along
        var vertex2 = boundingBoxPoints[leastExtremeDimension].Last(); // the dimension that had the fewest points
        boundingBoxPoints[leastExtremeDimension].RemoveAt(0);
        boundingBoxPoints[leastExtremeDimension].RemoveAt(boundingBoxPoints[leastExtremeDimension].Count - 1);
        var initialPoints = new List<int> { vertex1, vertex2 };
        VertexVisited[vertex1] = VertexVisited[vertex2] = true;
        CurrentVertex = vertex1; UpdateCenter();
        CurrentVertex = vertex2; UpdateCenter();
        var edgeVectors = new double[NumOfDimensions][];
        edgeVectors[0] = mathHelper.VectorBetweenVertices(vertex2, vertex1);
        // now the remaining vertices are just combined in one big list
        var extremes = boundingBoxPoints.SelectMany(x => x).ToList();
        // otherwise find the remaining points by maximizing the initial simplex volume
        var index = 1;
        while (index < NumOfDimensions && extremes.Any())
        {
            var bestVertex = -1;
            var bestEdgeVector = new double[] { };
            var maxVolume = Constants.DefaultPlaneDistanceTolerance;
            for (var i = extremes.Count - 1; i >= 0; i--)
            {
                // count backwards in order to remove potential duplicates
                var vIndex = extremes[i];
                if (initialPoints.Contains(vIndex)) extremes.RemoveAt(i);
                else
                {
                    edgeVectors[index] = mathHelper.VectorBetweenVertices(vIndex, vertex1);
                    var volume = mathHelper.GetSimplexVolume(edgeVectors, index, bigNumber);
                    if (maxVolume < volume)
                    {
                        maxVolume = volume;
                        bestVertex = vIndex;
                        bestEdgeVector = edgeVectors[index];
                    }
                }
            }
            extremes.Remove(bestVertex);
            if (bestVertex == -1) break;
            initialPoints.Add(bestVertex);
            edgeVectors[index++] = bestEdgeVector;
            CurrentVertex = bestVertex; UpdateCenter();
        }
        // hmm, there are not enough points on the bounding box to make a simplex. It is rare but entirely possibly.
        // As an extreme, the bounding box can be made in n dimensions from only 2 unique points. When we can't find
        // enough unique points, we start again with ALL the vertices. The following is a near replica of the code 
        // above, but instead of extremes, we consider "allVertices".
        if (initialPoints.Count <= NumOfDimensions)
        {
            var allVertices = Enumerable.Range(0, NumberOfVertices).ToList();
            while (index < NumOfDimensions && allVertices.Any())
            {
                var bestVertex = -1;
                var bestEdgeVector = new double[] { };
                var maxVolume = 0.0;
                for (var i = allVertices.Count - 1; i >= 0; i--)
                {
                    // count backwards in order to remove potential duplicates
                    var vIndex = allVertices[i];
                    if (initialPoints.Contains(vIndex)) allVertices.RemoveAt(i);
                    else
                    {
                        edgeVectors[index] = mathHelper.VectorBetweenVertices(vIndex, vertex1);
                        var volume = mathHelper.GetSimplexVolume(edgeVectors, index, bigNumber);
                        if (maxVolume < volume)
                        {
                            maxVolume = volume;
                            bestVertex = vIndex;
                            bestEdgeVector = edgeVectors[index];
                        }
                    }
                }
                allVertices.Remove(bestVertex);
                if (bestVertex == -1) break;
                initialPoints.Add(bestVertex);
                edgeVectors[index++] = bestEdgeVector;
                CurrentVertex = bestVertex; UpdateCenter();
            }
        }
        return initialPoints;
    }

    /// <summary>
    /// Check if 2 faces are adjacent and if so, update their AdjacentFaces array.
    /// </summary>
    /// <param name="l">The l.</param>
    /// <param name="r">The r.</param>
    private void UpdateAdjacency(ConvexFaceInternal l, ConvexFaceInternal r)
    {
        var lv = l.Vertices;
        var rv = r.Vertices;
        int i;

        // reset marks on the 1st face
        for (i = 0; i < lv.Length; i++) VertexVisited[lv[i]] = false;

        // mark all vertices on the 2nd face
        for (i = 0; i < rv.Length; i++) VertexVisited[rv[i]] = true;

        // find the 1st false index
        for (i = 0; i < lv.Length; i++) if (!VertexVisited[lv[i]]) break;

        // no vertex was marked
        if (i == NumOfDimensions) return;

        // check if only 1 vertex wasn't marked
        for (var j = i + 1; j < lv.Length; j++) if (!VertexVisited[lv[j]]) return;

        // if we are here, the two faces share an edge
        l.AdjacentFaces[i] = r.Index;

        // update the adj. face on the other face - find the vertex that remains marked
        for (i = 0; i < lv.Length; i++) VertexVisited[lv[i]] = false;
        for (i = 0; i < rv.Length; i++)
        {
            if (VertexVisited[rv[i]]) break;
        }
        r.AdjacentFaces[i] = l.Index;
    }

    private void FindBeyondVertices(ConvexFaceInternal face)
    {
        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();

        var beyondVertices = face.VerticesBeyond;
        MaxDistance = double.NegativeInfinity;
        FurthestVertex = 0;
        for (var i = 0; i < NumberOfVertices; i++)
        {
            if (VertexVisited[i]) continue;
            IsBeyond(face, beyondVertices, i);
        }

        face.FurthestVertex = FurthestVertex;

        //UnityEngine.Debug.Log("empty beyond time: " + stopwatch.Elapsed.TotalMilliseconds + " ms");
    }

    private void FindBeyondVertices(ConvexFaceInternal face, IndexBuffer beyond)
    {
        var beyondVertices = BeyondBuffer;

        MaxDistance = double.NegativeInfinity;
        FurthestVertex = 0;

        for (var i = 0; i < beyond.Count; i++)
        {
            var v = beyond[i];
            if (v == CurrentVertex) continue;
            IsBeyond(face, beyondVertices, v);
        }

        face.FurthestVertex = FurthestVertex;

        // Pull the old switch a roo (switch the face beyond buffers)
        var temp = face.VerticesBeyond;
        face.VerticesBeyond = beyondVertices;
        if (temp.Count > 0) temp.Clear();
        BeyondBuffer = temp;
    }

    private void FindBeyondVertices(ConvexFaceInternal face, IndexBuffer beyond, IndexBuffer beyond1)
    {
        var beyondVertices = BeyondBuffer;

        MaxDistance = double.NegativeInfinity;
        FurthestVertex = 0;
        int v;

        for (var i = 0; i < beyond1.Count; i++) VertexVisited[beyond1[i]] = true;
        VertexVisited[CurrentVertex] = false;
        for (var i = 0; i < beyond.Count; i++)
        {
            v = beyond[i];
            if (v == CurrentVertex) continue;
            VertexVisited[v] = false;
            IsBeyond(face, beyondVertices, v);
        }

        for (var i = 0; i < beyond1.Count; i++)
        {
            v = beyond1[i];
            if (VertexVisited[v]) IsBeyond(face, beyondVertices, v);
        }

        face.FurthestVertex = FurthestVertex;

        // Pull the old switch a roo (switch the face beyond buffers)
        var temp = face.VerticesBeyond;
        face.VerticesBeyond = beyondVertices;
        if (temp.Count > 0) temp.Clear();
        BeyondBuffer = temp;
    }

    private void IsBeyond(ConvexFaceInternal face, IndexBuffer beyondVertices, int v)
    {
        var distance = mathHelper.GetVertexDistance(v, face);
        if (distance >= PlaneDistanceTolerance)
        {
            if (distance > MaxDistance)
            {
                // If it's within the tolerance distance, use the lex. larger point
                if (distance - MaxDistance < PlaneDistanceTolerance)
                { // todo: why is this LexCompare necessary. Would seem to favor x over y over z (etc.)?
                    if (LexCompare(v, FurthestVertex) > 0)
                    {
                        MaxDistance = distance;
                        FurthestVertex = v;
                    }
                }
                else
                {
                    MaxDistance = distance;
                    FurthestVertex = v;
                }
            }
            beyondVertices.Add(v);
        }
    }

    private int LexCompare(int u, int v)
    {
        int uOffset = u * NumOfDimensions, vOffset = v * NumOfDimensions;
        for (var i = 0; i < NumOfDimensions; i++)
        {
            double x = Positions[uOffset + i], y = Positions[vOffset + i];
            var comp = x.CompareTo(y);
            if (comp != 0) return comp;
        }
        return 0;
    }
    #endregion

    #region Getters
    /// <summary>
    /// Gets the hull vertices.
    /// </summary>
    /// <typeparam name="TVertex">The type of the t vertex.</typeparam>
    /// <param name="data">The data.</param>
    /// <returns>TVertex[].</returns>
    internal ConvexVertex[] GetHullVertices(ConvexVertex[] data)
    {
        var cellCount = ConvexFaces.Count;
        var hullVertexCount = 0;

        for (var i = 0; i < NumberOfVertices; i++) VertexVisited[i] = false;

        for (var i = 0; i < cellCount; i++)
        {
            var vs = FacePool[ConvexFaces[i]].Vertices;
            for (var j = 0; j < vs.Length; j++)
            {
                var v = vs[j];
                if (!VertexVisited[v])
                {
                    VertexVisited[v] = true;
                    hullVertexCount++;
                }
            }
        }

        var result = new ConvexVertex[hullVertexCount];
        for (var i = 0; i < NumberOfVertices; i++)
        {
            if (VertexVisited[i]) result[--hullVertexCount] = data[i];
        }

        return result;
    }

    /// <summary>
    /// Finds the convex hull and creates the TFace objects.
    /// </summary>
    /// <typeparam name="TFace">The type of the t face.</typeparam>
    /// <typeparam name="TVertex">The type of the t vertex.</typeparam>
    /// <returns>TFace[].</returns>
    internal Face[] GetConvexFaces()
    {
        var faces = ConvexFaces;
        var cellCount = faces.Count;
        var cells = new Face[cellCount];

        for (var i = 0; i < cellCount; i++)
        {
            var face = FacePool[faces[i]];
            var vertices = new ConvexVertex[NumOfDimensions];
            for (var j = 0; j < NumOfDimensions; j++)
            {
                vertices[j] = Vertices[face.Vertices[j]];
            }

            cells[i] = new Face
            {
                Vertices = vertices,
                Adjacency = new Face[NumOfDimensions],
                Normal = face.Normal
            };
            face.Tag = i;
        }

        for (var i = 0; i < cellCount; i++)
        {
            var face = FacePool[faces[i]];
            var cell = cells[i];
            for (var j = 0; j < NumOfDimensions; j++)
            {
                if (face.AdjacentFaces[j] < 0) continue;
                cell.Adjacency[j] = cells[FacePool[face.AdjacentFaces[j]].Tag];
            }

            // Fix the vertex orientation.
            if (face.IsNormalFlipped)
            {
                var tempVertex = cell.Vertices[0];
                cell.Vertices[0] = cell.Vertices[NumOfDimensions - 1];
                cell.Vertices[NumOfDimensions - 1] = tempVertex;

                var tempAdj = cell.Adjacency[0];
                cell.Adjacency[0] = cell.Adjacency[NumOfDimensions - 1];
                cell.Adjacency[NumOfDimensions - 1] = tempAdj;
            }
        }

        return cells;
    }
    #endregion

    //start reading from here
    private void UpdateCenter()
    {
        for (var i = 0; i < NumOfDimensions; i++) Center[i] *= ConvexHullSize;
        ConvexHullSize += 1;
        var f = 1.0 / ConvexHullSize;
        var co = CurrentVertex * NumOfDimensions;
        for (var i = 0; i < NumOfDimensions; i++) Center[i] = f * (Center[i] + Positions[co + i]);
    }


    private void TagAffectedFaces(ConvexFaceInternal currentFace)
    {
        AffectedFaceBuffer.Clear();
        AffectedFaceBuffer.Add(currentFace.Index);
        TraverseAffectedFaces(currentFace.Index);
    }

    /// <summary>
    /// Recursively traverse all the relevant faces.
    /// </summary>
    /// <param name="currentFace">The current face.</param>
    private void TraverseAffectedFaces(int currentFace)
    {
        TraverseStack.Clear();
        TraverseStack.Push(currentFace);
        AffectedFaceFlags[currentFace] = true;

        while (TraverseStack.Count > 0)
        {
            var top = FacePool[TraverseStack.Pop()];
            for (var i = 0; i < NumOfDimensions; i++)
            {
                var adjFace = top.AdjacentFaces[i];

                if (!AffectedFaceFlags[adjFace] &&
                    mathHelper.GetVertexDistance(CurrentVertex, FacePool[adjFace]) >= PlaneDistanceTolerance)
                {
                    AffectedFaceBuffer.Add(adjFace);
                    AffectedFaceFlags[adjFace] = true;
                    TraverseStack.Push(adjFace);
                }
            }
        }
    }

    /// <summary>
    /// Removes the faces "covered" by the current vertex and adds the newly created ones.
    /// </summary>
    /// <returns><c>true</c> if possible, <c>false</c> otherwise.</returns>
    private bool CreateCone()
    {
        var currentVertexIndex = CurrentVertex;
        ConeFaceBuffer.Clear();

        for (var fIndex = 0; fIndex < AffectedFaceBuffer.Count; fIndex++)
        {
            var oldFaceIndex = AffectedFaceBuffer[fIndex];
            var oldFace = FacePool[oldFaceIndex];

            // Find the faces that need to be updated
            var updateCount = 0;
            for (var i = 0; i < NumOfDimensions; i++)
            {
                var af = oldFace.AdjacentFaces[i];
                if (!AffectedFaceFlags[af]) // Tag == false when oldFaces does not contain af
                {
                    UpdateBuffer[updateCount] = af;
                    UpdateIndices[updateCount] = i;
                    ++updateCount;
                }
            }

            for (var i = 0; i < updateCount; i++)
            {
                var adjacentFace = FacePool[UpdateBuffer[i]];

                var oldFaceAdjacentIndex = 0;
                var adjFaceAdjacency = adjacentFace.AdjacentFaces;
                for (var j = 0; j < adjFaceAdjacency.Length; j++)
                {
                    if (oldFaceIndex == adjFaceAdjacency[j])
                    {
                        oldFaceAdjacentIndex = j;
                        break;
                    }
                }

                var forbidden = UpdateIndices[i]; // Index of the face that corresponds to this adjacent face
                var newFaceIndex = ObjectManager.GetFace();
                var newFace = FacePool[newFaceIndex];
                var vertices = newFace.Vertices;
                for (var j = 0; j < NumOfDimensions; j++) vertices[j] = oldFace.Vertices[j];
                var oldVertexIndex = vertices[forbidden];

                int orderedPivotIndex;

                // correct the ordering
                if (currentVertexIndex < oldVertexIndex)
                {
                    orderedPivotIndex = 0;
                    for (var j = forbidden - 1; j >= 0; j--)
                    {
                        if (vertices[j] > currentVertexIndex) vertices[j + 1] = vertices[j];
                        else
                        {
                            orderedPivotIndex = j + 1;
                            break;
                        }
                    }
                }
                else
                {
                    orderedPivotIndex = NumOfDimensions - 1;
                    for (var j = forbidden + 1; j < NumOfDimensions; j++)
                    {
                        if (vertices[j] < currentVertexIndex) vertices[j - 1] = vertices[j];
                        else
                        {
                            orderedPivotIndex = j - 1;
                            break;
                        }
                    }
                }

                vertices[orderedPivotIndex] = CurrentVertex;

                if (!mathHelper.CalculateFacePlane(newFace, Center))
                {
                    return false;
                }

                ConeFaceBuffer.Add(MakeDeferredFace(newFace, orderedPivotIndex, adjacentFace, oldFaceAdjacentIndex, oldFace));
            }
        }

        return true;
    }
    private DeferredFace MakeDeferredFace(ConvexFaceInternal face, int faceIndex, ConvexFaceInternal pivot,
    int pivotIndex, ConvexFaceInternal oldFace)
    {
        var ret = ObjectManager.GetDeferredFace();

        ret.Face = face;
        ret.FaceIndex = faceIndex;
        ret.Pivot = pivot;
        ret.PivotIndex = pivotIndex;
        ret.OldFace = oldFace;

        return ret;
    }

    /// <summary>
    /// Commits a cone and adds a vertex to the convex hull.
    /// </summary>
    private void CommitCone()
    {
        // Fill the adjacency.
        for (var i = 0; i < ConeFaceBuffer.Count; i++)
        {
            var face = ConeFaceBuffer[i];

            var newFace = face.Face;
            var adjacentFace = face.Pivot;
            var oldFace = face.OldFace;
            var orderedPivotIndex = face.FaceIndex;

            newFace.AdjacentFaces[orderedPivotIndex] = adjacentFace.Index;
            adjacentFace.AdjacentFaces[face.PivotIndex] = newFace.Index;

            // let there be a connection.
            for (var j = 0; j < NumOfDimensions; j++)
            {
                if (j == orderedPivotIndex) continue;
                var connector = ObjectManager.GetConnector();
                connector.Update(newFace, j, NumOfDimensions);
                ConnectFace(connector);
            }

            // the id adjacent face on the hull? If so, we can use simple method to find beyond vertices.
            if (adjacentFace.VerticesBeyond.Count == 0)
                FindBeyondVertices(newFace, oldFace.VerticesBeyond);
            // it is slightly more effective if the face with the lower number of beyond vertices comes first.
            else if (adjacentFace.VerticesBeyond.Count < oldFace.VerticesBeyond.Count)
                FindBeyondVertices(newFace, adjacentFace.VerticesBeyond, oldFace.VerticesBeyond);
            else
                FindBeyondVertices(newFace, oldFace.VerticesBeyond, adjacentFace.VerticesBeyond);

            // This face will definitely lie on the hull
            if (newFace.VerticesBeyond.Count == 0)
            {
                ConvexFaces.Add(newFace.Index);
                UnprocessedFaces.Remove(newFace);
                ObjectManager.DepositVertexBuffer(newFace.VerticesBeyond);
                newFace.VerticesBeyond = EmptyBuffer;
            }
            else // Add the face to the list
            {
                UnprocessedFaces.Add(newFace);
            }

            // recycle the object.
            ObjectManager.DepositDeferredFace(face);
        }

        // Recycle the affected faces.
        for (var fIndex = 0; fIndex < AffectedFaceBuffer.Count; fIndex++)
        {
            var face = AffectedFaceBuffer[fIndex];
            UnprocessedFaces.Remove(FacePool[face]);
            ObjectManager.DepositFace(face);
        }
    }

    private void ConnectFace(FaceConnector connector)
    {
        var index = connector.HashCode % Constants.ConnectorTableSize;
        var list = ConnectorTable[index];

        for (var current = list.First; current != null; current = current.Next)
        {
            if (FaceConnector.AreConnectable(connector, current, NumOfDimensions))
            {
                list.Remove(current);
                FaceConnector.Connect(current, connector);
                current.Face = null;
                connector.Face = null;
                ObjectManager.DepositConnector(current);
                ObjectManager.DepositConnector(connector);
                return;
            }
        }

        list.Add(connector);
    }
    //end here


    /// handle the case where the current vertex is singular
    private void HandleSingular()
    {
        RollbackCenter();
        SingularVertices.Add(CurrentVertex);

        // This means that all the affected faces must be on the hull and that all their "vertices beyond" are singular.
        for (var fIndex = 0; fIndex < AffectedFaceBuffer.Count; fIndex++)
        {
            var face = FacePool[AffectedFaceBuffer[fIndex]];
            var vb = face.VerticesBeyond;
            for (var i = 0; i < vb.Count; i++)
            {
                SingularVertices.Add(vb[i]);
            }

            ConvexFaces.Add(face.Index);
            UnprocessedFaces.Remove(face);
            ObjectManager.DepositVertexBuffer(face.VerticesBeyond);
            face.VerticesBeyond = EmptyBuffer;
        }
    }

    /// Recalculates the centroid of the current hull.
    private void RollbackCenter()
    {
        for (var i = 0; i < NumOfDimensions; i++) Center[i] *= ConvexHullSize;
        ConvexHullSize -= 1;
        var f = ConvexHullSize > 0 ? 1.0 / ConvexHullSize : 0.0;
        var co = CurrentVertex * NumOfDimensions;
        for (var i = 0; i < NumOfDimensions; i++) Center[i] = f * (Center[i] - Positions[co + i]);
    }
}
