
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;

[Serializable]
public class CustomScenarioSaveData
{
    public string name;
    public List<ScenarioObjectData> objects = new List<ScenarioObjectData>();

    // Si el JSON antiguo no contiene este campo, se utilizará GPS.
    public ConnectionConfig.CoordinateSystem coordinateSystem =
        ConnectionConfig.CoordinateSystem.GPS;

    public bool hasStopwatch;
    public bool hasCountdown;
    public float countdownTime;
}

public static class ScenarioPersistence
{
    private static string ScenariosFolder
    {
        get
        {
            return Path.Combine(Application.persistentDataPath, "Scenarios");
        }
    }

    public static bool SaveScenario(
        string scenarioName,
        List<ScenarioObjectData> objects,
        bool hasStopwatch,
        bool hasCountdown,
        float countdownTime,
        ConnectionConfig.CoordinateSystem coordinateSystem =
            ConnectionConfig.CoordinateSystem.GPS)
    {
        return SaveScenario(scenarioName, objects, hasStopwatch, hasCountdown, countdownTime, coordinateSystem, out _);
    }

    internal static bool SaveScenario(string scenarioName, List<ScenarioObjectData> objects,
        bool hasStopwatch, bool hasCountdown, float countdownTime,
        ConnectionConfig.CoordinateSystem coordinateSystem, out string error)
    {
        if (string.IsNullOrWhiteSpace(scenarioName))
        {
            error = "Enter a scenario name before saving.";
            Debug.LogError(error);
            return false;
        }

        CustomScenarioSaveData data = new CustomScenarioSaveData
        {
            name = scenarioName,
            objects = objects,
            coordinateSystem = coordinateSystem,
            hasStopwatch = hasStopwatch,
            hasCountdown = hasCountdown,
            countdownTime = countdownTime
        };

        string filePath = Path.Combine(
            ScenariosFolder,
            MakeSafeFileName(scenarioName) + ".json"
        );

        string temporaryPath = null;
        try
        {
            Directory.CreateDirectory(ScenariosFolder);
            if (File.Exists(filePath))
            {
                error = $"A scenario named «{scenarioName}» already exists.";
                Debug.LogError(error);
                return false;
            }

            string json = JsonConvert.SerializeObject(data, Formatting.Indented);
            temporaryPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, filePath);
            temporaryPath = null;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is JsonException)
        {
            error = $"Could not save «{scenarioName}». {exception.Message}";
            Debug.LogError(error);
            return false;
        }
        finally
        {
            if (temporaryPath != null)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    Debug.LogWarning($"No se pudo limpiar el fichero temporal «{temporaryPath}». {exception.Message}");
                }
            }
        }

        error = "";
        Debug.Log("Escenario guardado en: " + filePath);
        return true;
    }

    public static CustomScenarioSaveData LoadScenario(string scenarioName)
    {
        string filePath = Path.Combine(
            ScenariosFolder,
            MakeSafeFileName(scenarioName) + ".json"
        );

        if (!File.Exists(filePath))
        {
            Debug.LogError("No existe el escenario: " + filePath);
            return null;
        }

        CustomScenarioSaveData data;
        try
        {
            string json = File.ReadAllText(filePath);
            data = JsonConvert.DeserializeObject<CustomScenarioSaveData>(json);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
        {
            Debug.LogError($"No se pudo leer el escenario «{scenarioName}». {error.Message}");
            return null;
        }

        if (data == null || data.objects == null ||
            !Enum.IsDefined(typeof(ConnectionConfig.CoordinateSystem), data.coordinateSystem))
        {
            Debug.LogError($"Sistema de coordenadas no válido en el escenario «{scenarioName}».");
            return null;
        }

        return data;
    }

    public static List<string> GetSavedScenarioNames()
    {
        List<string> names = new List<string>();

        if (!Directory.Exists(ScenariosFolder))
            return names;

        string[] files = Directory.GetFiles(ScenariosFolder, "*.json");

        foreach (string file in files)
        {
            names.Add(Path.GetFileNameWithoutExtension(file));
        }

        return names;
    }

    public static bool DeleteScenario(string scenarioName)
    {
        return DeleteScenario(scenarioName, out _);
    }

    internal static bool DeleteScenario(string scenarioName, out string error)
    {
        string filePath = Path.Combine(
            ScenariosFolder,
            MakeSafeFileName(scenarioName) + ".json"
        );

        if (!File.Exists(filePath))
        {
            error = $"Scenario «{scenarioName}» was not found.";
            return false;
        }

        try
        {
            File.Delete(filePath);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            error = $"Could not delete «{scenarioName}». {exception.Message}";
            Debug.LogError(error);
            return false;
        }

        error = "";
        return true;
    }

    private static string MakeSafeFileName(string fileName)
    {
        foreach (char invalidChar in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(invalidChar, '_');
        }

        return fileName.Trim();
    }
}
