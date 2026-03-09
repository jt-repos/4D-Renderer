using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public class PerformanceMonitor : MonoBehaviour
{
    [SerializeField] private TextAsset monitorJson;
    [SerializeField] private string notes;

    // Define classes to match the JSON structure
    [Serializable]
    public class MonitorData
    {
        public string date;
        public string notes;
        public List<ObjectData> objects = new List<ObjectData>();
    }

    [Serializable]
    public class ObjectData
    {
        public int instanceId;
        public int startVertices;
        public int startEdges;
        public List<HullData> hulls;
    }

    [Serializable]
    public class HullData
    {
        public int frameNumber;
        public int vertexCount;
        public int edgeCount;
        public double totalTime;
        public double initTime;
        public double updateTime;
        public int loopCount;
    }

    private List<MonitorData> data;
    private MonitorData dataThisRun;
    private string filePath;

    void Start()
    {
        filePath = AssetDatabase.GetAssetPath(monitorJson);
        string jsonString = LoadJsonFromFile(filePath);
        data = DeserialiseJson(jsonString);

        // Setup data for this run
        dataThisRun = new MonitorData
        {
            date = DateTime.Now.ToString(),
            notes = notes,
            objects = new List<ObjectData>()
        };
    }

    private List<MonitorData> DeserialiseJson(string jsonString)
    {
        if (!string.IsNullOrEmpty(jsonString))
        {
            try
            {
                return JsonUtility.FromJson<List<MonitorData>>(jsonString);
            }
            catch (Exception e)
            {
                Debug.LogError("Error parsing JSON: " + e.Message);
            }
        }
        return new List<MonitorData>(); // Create empty data object if no existing string
    }

    public void RegisterObject(int instanceId, int vertices, int edges)
    {
        ObjectData obj = new ObjectData
        {
            instanceId = instanceId,
            startVertices = vertices,
            startEdges = edges,
            hulls = new List<HullData>()
        };
        dataThisRun.objects.Add(obj);
    }

    public void AddHullData(int instanceId, HullData hullData)
    {
        int index = dataThisRun.objects.FindIndex(obj => obj.instanceId == instanceId);
        dataThisRun.objects[index].hulls.Add(hullData);
    }

    private void OnApplicationQuit()
    {
        // Save data when the application is closed
        data.Add(dataThisRun);
        var jsonString = JsonUtility.ToJson(data, true);
        SaveJsonToFile(filePath, JsonUtility.ToJson(dataThisRun, true));
    }

    string LoadJsonFromFile(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception e)
        {
            Debug.LogError("Error loading JSON file: " + e.Message);
            return null;
        }
    }

    void SaveJsonToFile(string path, string jsonData)
    {
        try
        {
            // Create the directory if it doesn't exist
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            // Write the JSON data to the file with indentation for readability
            File.WriteAllText(path, jsonData, Encoding.UTF8);
            Debug.Log("JSON data saved to: " + path);
        }
        catch (Exception e)
        {
            Debug.LogError("Error saving JSON file: " + e.Message);
        }
    }
}