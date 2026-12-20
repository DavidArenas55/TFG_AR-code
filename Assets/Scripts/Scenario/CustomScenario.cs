
using System.Collections.Generic;
using UnityEngine;

public static class CustomScenario
{
    internal static bool TryGetTakeoffFrame(out Pose? frame)
    {
        frame = null;
        if (ConnectionConfig.CustomCoordinateSystem != ConnectionConfig.CoordinateSystem.Local)
            return true;

        var rig = Object.FindFirstObjectByType<VirtualDroneTelemetry>();
        if (rig == null)
        {
            Debug.LogError("El escenario requiere una referencia de despegue.");
            return false;
        }

        Pose takeoff = rig.TakeoffPose;
        frame = new Pose(takeoff.position, Quaternion.Euler(0, takeoff.rotation.eulerAngles.y, 0));
        return true;
    }

    internal static Vector3 GetObjectPosition(ScenarioObjectData obj, WorldAnchor worldAnchor, Pose? takeoffFrame)
    {
        if (ConnectionConfig.CustomCoordinateSystem == ConnectionConfig.CoordinateSystem.GPS)
        {
            return worldAnchor.GPSToUnity(obj.latitude, obj.longitude) +
                new Vector3(0, (float)obj.altitude, 0) + Vector3.down;
        }

        var position = new Vector3(obj.localX, obj.localY, obj.localZ);
        if (takeoffFrame is Pose frame)
            return frame.position + frame.rotation * position;

        return position + Vector3.down;
    }

    internal static Quaternion GateSpawnRotation(string type, float heading)
    {
        return type switch
        {
            "Arc" or "Square" => Quaternion.Euler(0, heading + 180f + 18f, 0),
            "Tunnel" => Quaternion.Euler(90, heading + 90f, 0),
            _ => Quaternion.Euler(90, heading, 0)
        };
    }

    public static int Load(
        Transform parent,
        WorldAnchor worldAnchor,
        List<ScenarioObjectData> objects,
        GameObject ring,
        GameObject arc,
        GameObject tunnel,
        GameObject square,
        GameObject cylinder,
        GameObject circleTakeOff,
        GameObject circleLand,
        GameObject wallLeft,
        GameObject wallRight,
        GameObject wallMiddle)
    {
        if (!TryGetTakeoffFrame(out Pose? takeoffFrame))
            return 0;

        float takeoffHeading = takeoffFrame?.rotation.eulerAngles.y ?? 0f;
        int globalCircuitIndexCounter = 0;

        foreach (var obj in objects)
        {
            Vector3 position = GetObjectPosition(obj, worldAnchor, takeoffFrame);
            float heading = takeoffHeading + (float)obj.heading;
            Quaternion rotation = GateSpawnRotation(obj.type, heading);

            GameObject instantiatedObj = null;

            switch (obj.type)
            {
                case "Ring":
                    instantiatedObj = Object.Instantiate(
                        ring, position, rotation, parent);

                    float ringDiameter = obj.diameter ?? 2f;
                    float ringScale = ringDiameter / 200f;
                    instantiatedObj.transform.localScale =
                        new Vector3(ringScale, ringScale, ringScale);
                    break;

                case "Arc":
                    instantiatedObj = Object.Instantiate(
                        arc, position, rotation, parent);
                    break;

                case "Tunnel":
                    instantiatedObj = Object.Instantiate(
                        tunnel, position, rotation, parent);
                    break;

                case "Square":
                    Vector3 squarePosition = takeoffFrame.HasValue ? position : position + 2f * Vector3.down;
                    instantiatedObj = Object.Instantiate(
                        square, squarePosition, rotation, parent);
                    break;

                case "Cylinder":
                    if (obj.rotation == "Clockwise")
                    {
                        rotation = Quaternion.Euler(
                            180, heading + 18f + 55f, 0);
                    }
                    else
                    {
                        rotation = Quaternion.Euler(
                            0, heading + 18f, 0);
                    }

                    Vector3 cylinderPosition = takeoffFrame.HasValue ? position : position + 6f * Vector3.up;
                    instantiatedObj = Object.Instantiate(
                        cylinder, cylinderPosition, rotation, parent);
                    break;

                case "HTakeoff":
                    rotation = Quaternion.Euler(0, heading, 0);

                    instantiatedObj = Object.Instantiate(
                        circleTakeOff, position, rotation, parent);
                    break;

                case "HLand":
                    rotation = Quaternion.Euler(0, heading, 0);

                    instantiatedObj = Object.Instantiate(
                        circleLand, position, rotation, parent);
                    break;

                case "Wall":
                    int middleWallCount = obj.width.Value - 2;
                    Vector3 basePosition = takeoffFrame.HasValue ? position : position + 0.5f * Vector3.up;
                    int floorCount = obj.height.Value;
                    int wallCount = 0;

                    foreach (Transform child in parent)
                    {
                        if (child.name.StartsWith("Wall_"))
                        {
                            wallCount++;
                        }
                    }

                    MazeScenario.BuildWall(
                        parent,
                        middleWallCount,
                        heading,
                        basePosition,
                        floorCount,
                        wallCount + 1,
                        wallLeft,
                        wallRight,
                        wallMiddle
                    );
                    break;
            }

            // Configuración del GateTrigger para objetos tipo gate.
            // Las gemas tienen instantiatedObj == null.
            if (instantiatedObj != null &&
                (obj.circuitTarget == true || obj.endGameObject == true))
            {
                GateTrigger waypoint =
                    instantiatedObj.GetComponentInChildren<GateTrigger>();

                if (waypoint == null)
                    waypoint = instantiatedObj.AddComponent<GateTrigger>();

                if (obj.circuitTarget == true)
                    waypoint.waypointIndex = globalCircuitIndexCounter;

                if (obj.endGameObject == true)
                    waypoint.isFinalTarget = true;
            }

            if (obj.circuitTarget == true)
                globalCircuitIndexCounter++;
        }

        return globalCircuitIndexCounter;
    }
}
