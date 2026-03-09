using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

[Serializable]
public struct Euler4
{
    public Euler4(float xy, float yz, float xz, float xw, float yw, float zw)
    {
        XY = xy;
        YZ = yz;
        XZ = xz;
        XW = xw;
        YW = yw;
        ZW = zw;
    }

    [Range(-180, +180)]
    public float XY; // Z (W)
    [Range(-180, +180)]
    public float YZ; // X (w)
    [Range(-180, +180)]
    public float XZ; // Y (W)
    [Range(-180, +180)]
    public float XW; // Y Z
    [Range(-180, +180)]
    public float YW; // X Z
    [Range(-180, +180)]
    public float ZW; // X Y
}

public static class Matrix4x4Extensions
{
    public static Vector4 MultiplyVector4(this Matrix4x4 matrix, Vector4 vector)
    {
        Vector4 result = default;
        result.x = matrix.m00 * vector.x + matrix.m01 * vector.y + matrix.m02 * vector.z + matrix.m03 * vector.w;
        result.y = matrix.m10 * vector.x + matrix.m11 * vector.y + matrix.m12 * vector.z + matrix.m13 * vector.w;
        result.z = matrix.m20 * vector.x + matrix.m21 * vector.y + matrix.m22 * vector.z + matrix.m23 * vector.w;
        result.w = matrix.m30 * vector.x + matrix.m31 * vector.y + matrix.m32 * vector.z + matrix.m33 * vector.w;
        return result;
    }

    public static Matrix4x4 RotateXY(float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        Matrix4x4 m = new Matrix4x4();
        m.SetColumn(0, new Vector4(c, -s, 0, 0));
        m.SetColumn(1, new Vector4(s, c, 0, 0));
        m.SetColumn(2, new Vector4(0, 0, 1, 0));
        m.SetColumn(3, new Vector4(0, 0, 0, 1));
        return m;
    }

    public static Matrix4x4 RotateXY(this Matrix4x4 m, float a)
    {
        return m * RotateXY(a);
    }

    public static Matrix4x4 RotateYZ(float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        Matrix4x4 m = new Matrix4x4();
        m.SetColumn(0, new Vector4(1, 0, 0, 0));
        m.SetColumn(1, new Vector4(0, c, -s, 0));
        m.SetColumn(2, new Vector4(0, s, c, 0));
        m.SetColumn(3, new Vector4(0, 0, 0, 1));
        return m;
    }
    public static Matrix4x4 RotateYZ(this Matrix4x4 m, float a)
    {
        return m * RotateYZ(a);
    }

    public static Matrix4x4 RotateXZ(float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        Matrix4x4 m = new Matrix4x4();
        m.SetColumn(0, new Vector4(c, 0, s, 0));
        m.SetColumn(1, new Vector4(0, 1, 0, 0));
        m.SetColumn(2, new Vector4(-s, 0, c, 0));
        m.SetColumn(3, new Vector4(0, 0, 0, 1));
        return m;
    }
    public static Matrix4x4 RotateXZ(this Matrix4x4 m, float a)
    {
        return m * RotateXZ(a);
    }

    public static Matrix4x4 RotateXW(float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        Matrix4x4 m = new Matrix4x4();
        m.SetColumn(0, new Vector4(c, 0, 0, -s));
        m.SetColumn(1, new Vector4(0, 1, 0, 0));
        m.SetColumn(2, new Vector4(0, 0, 1, 0));
        m.SetColumn(3, new Vector4(s, 0, 0, c));
        return m;
    }
    public static Matrix4x4 RotateXW(this Matrix4x4 m, float a)
    {
        return m * RotateXW(a);
    }

    public static Matrix4x4 RotateYW(float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        Matrix4x4 m = new Matrix4x4();
        m.SetColumn(0, new Vector4(1, 0, 0, 0));
        m.SetColumn(1, new Vector4(0, c, 0, s));
        m.SetColumn(2, new Vector4(0, 0, 1, 0));
        m.SetColumn(3, new Vector4(0, -s, 0, c));
        return m;
    }
    public static Matrix4x4 RotateYW(this Matrix4x4 m, float a)
    {
        return m * RotateYW(a);
    }

    public static Matrix4x4 RotateZW(float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        Matrix4x4 m = new Matrix4x4();
        m.SetColumn(0, new Vector4(1, 0, 0, 0));
        m.SetColumn(1, new Vector4(0, 1, 0, 0));
        m.SetColumn(2, new Vector4(0, 0, c, s));
        m.SetColumn(3, new Vector4(0, 0, -s, c));
        return m;
    }
    public static Matrix4x4 RotateZW(this Matrix4x4 m, float a)
    {
        return m * RotateZW(a);
    }
}

public class Transform4D : MonoBehaviour
{
    [Header("Mesh4D")]
    public Mesh4D mesh4D;
    private int numVertices;

    [Header("Transform")]
    public Vector4 position;
    public Euler4 rotation;
    public Vector4 scale = new Vector4(1, 1, 1, 1);
    private Matrix4x4 rotationMatrix;
    public List<float> intersectionTimes;
    public List<float> hullTimes;
    public List<float> meshTimes;
    public List<float> transformTimes;
    public List<float> frameTimes;
    public List<int> vertexCount;
    ProfilerRecorder timeRecorder;
    private PerformanceMonitor monitor;

    private void Start()
    {
        //DebugVertices();
        hullTimes = new List<float>();
        meshTimes = new List<float>(); 
        intersectionTimes = new List<float>();
        transformTimes = new List<float>();
        frameTimes = new List<float>();
        vertexCount = new List<int>();
        monitor = transform.parent.GetComponent<PerformanceMonitor>();
        numVertices = mesh4D.initialVertices.Length;
        timeRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time");
    }

    private void Update()
    {
        frameTimes.Add(Time.deltaTime*1000);
        rotationMatrix = UpdateRotationMatrix();

        TransformVertices();
        UpdateMesh();
    }

    private void OnApplicationQuit()
    {
        UnityEngine.Debug.Log(ToCsv());
        File.WriteAllText("C:\\Unity Projects\\My project\\Assets\\Scripts\\frame_data.csv", ToCsv());
    }

    public Vector4 Transform(Vector4 initialVector)
    {
        Vector4 vector4 = new Vector4(initialVector.x, initialVector.y, initialVector.z, initialVector.w);
        vector4 += position;

        // Rotates around zero
        vector4 = rotationMatrix.MultiplyVector4(vector4);
        //Vector4 test = rotationMatrix.MultiplyVector4(initialVector);

        // Scales around zero
        vector4.x *= scale.x;
        vector4.y *= scale.y;
        vector4.z *= scale.z;
        vector4.w *= scale.w;

        // Translates
        return new Vector4(vector4.x, vector4.y, vector4.z, vector4.w);
    }


    private void TransformVertices()
    {
        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();
        for (int i = 0; i < numVertices; i++)
        {
            Vector4 vector = new Vector4(mesh4D.initialVertices[i].x, mesh4D.initialVertices[i].y, mesh4D.initialVertices[i].z, mesh4D.initialVertices[i].w);
            mesh4D.transformedVertices[i] = Transform(vector);
        }
        transformTimes.Add(stopwatch.ElapsedMilliseconds);   
    }

    private Matrix4x4 UpdateRotationMatrix()
    {
        float radians = Mathf.Deg2Rad;
        return Matrix4x4.identity
            .RotateXY(rotation.XY * radians)
            .RotateYZ(rotation.YZ * radians)
            .RotateXZ(rotation.XZ * radians)
            .RotateXW(rotation.XW * radians)
            .RotateYW(rotation.YW * radians)
            .RotateZW(rotation.ZW * radians);
    }

    private void UpdateMesh()
    {
        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();

        var mesh = mesh4D.GetIntersectionMesh();
        GetComponent<MeshFilter>().mesh = mesh;
        intersectionTimes.Add(mesh4D.intersectionTime);
        hullTimes.Add(mesh4D.hullTime);
        meshTimes.Add(mesh4D.meshTime);
        vertexCount.Add(mesh.vertexCount);
        if (mesh4D.hullData == null || mesh == null) return;

        //fill out missing variables of hull data
        mesh4D.hullData.totalTime = stopwatch.Elapsed.TotalMilliseconds;
        mesh4D.hullData.frameNumber = Time.frameCount;
        mesh4D.hullData.vertexCount = mesh.vertexCount;
        mesh4D.hullData.edgeCount = mesh.triangles.Length + mesh.vertexCount - 2;
        //UnityEngine.Debug.Log("transform4d: " + gameObject.GetInstanceID());
        monitor.AddHullData(gameObject.GetInstanceID(), mesh4D.hullData);

        //UnityEngine.Debug.Log("Total time: " + stopwatch.Elapsed.TotalMilliseconds + " ms");
        //DebugVertices();
    }

    private void DebugVertices()
    {
        for (int i = 0; i < numVertices; i++)
        {
            UnityEngine.Debug.Log(string.Join("vertex ", i, mesh4D.initialVertices[i]));
        }
    }

    public string ToCsv()
    {
        StringBuilder sb = new StringBuilder();

        sb.Append("frameTimes, ");
        for (int i = 0; i < frameTimes.Count; i++)
        {
            sb.Append(frameTimes[i].ToString(CultureInfo.InvariantCulture));
            if (i < frameTimes.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        sb.Append("transformTimes, ");
        for (int i = 0; i < transformTimes.Count; i++)
        {
            sb.Append(transformTimes[i].ToString(CultureInfo.InvariantCulture));
            if (i < transformTimes.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        sb.Append("meshTimes, ");
        for (int i = 0; i < meshTimes.Count; i++)
        {
            sb.Append(meshTimes[i].ToString(CultureInfo.InvariantCulture));
            if (i < meshTimes.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        sb.Append("hullTimes, ");
        for (int i = 0; i < hullTimes.Count; i++)
        {
            sb.Append(hullTimes[i].ToString(CultureInfo.InvariantCulture));
            if (i < hullTimes.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        sb.Append("intersectionTimes, ");
        for (int i = 0; i < intersectionTimes.Count; i++)
        {
            sb.Append(intersectionTimes[i].ToString(CultureInfo.InvariantCulture));
            if (i < intersectionTimes.Count - 1)
            {
                sb.Append(", ");
            }
        }
        sb.AppendLine();

        sb.Append("vertexCount, ");
        for (int i = 0; i < vertexCount.Count; i++)
        {
            sb.Append(vertexCount[i].ToString(CultureInfo.InvariantCulture));
            if (i < vertexCount.Count - 1)
            {
                sb.Append(", ");
            }
        }
        return sb.ToString();
    }
}