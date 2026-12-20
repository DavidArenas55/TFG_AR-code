using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneManagement : MonoBehaviour
{
    private bool leavingSimulation;
 
    public void LoadOpenGameScene()
    {
        SceneManager.LoadSceneAsync("OpenGameScene");
    }

    public void LoadMenuScene()
    {
        SceneManager.LoadSceneAsync("MenuScene");
    }

    public void EndGameAndLoadResults()
    {
        if (leavingSimulation)
            return;

        StopGamePresentation();
        LoadResultsScene();
    }

    internal void AbandonSimulation()
    {
        if (leavingSimulation || ConnectionConfig.SelectedDrone != ConnectionConfig.DroneType.GPS ||
            ConnectionConfig.SelectedMode != ConnectionConfig.Mode.Simulation)
            return;

        leavingSimulation = true;
        var timer = FindFirstObjectByType<RaceTimer>();
        if (timer != null)
            timer.StopTimer();

        StopGamePresentation();
        DroneConnectionManager.Instance?.Disconnect();
        GameResults.Reset();
        ConnectionConfig.SelectedScenario = ConnectionConfig.Scenario.None;
        ConnectionConfig.DroneFlowLevel = 0;
        ConnectionConfig.CustomCoordinateSystem = ConnectionConfig.CoordinateSystem.GPS;
        ConnectionConfig.CustomScenarioObjects.Clear();
        ConnectionConfig.CustomScenarioName = "";
        ConnectionConfig.CustomHasStopwatch = false;
        ConnectionConfig.CustomHasCountdown = false;
        ConnectionConfig.CustomCountdownTime = 0f;
        ConnectionConfig.ConnectRequested = false;
        LoadMenuScene();
    }

    private void StopGamePresentation()
    {
        // Detener el vídeo
        WebCamDisplay webcamDisplay = FindFirstObjectByType<WebCamDisplay>();
        if (webcamDisplay != null)
        {
            webcamDisplay.StopWebcam();
        }

        // Destruir los objetos persistentes de telemetría
        VirtualDroneTelemetry droneObject = FindFirstObjectByType<VirtualDroneTelemetry>();
        if (droneObject != null)
        {
            Destroy(droneObject.gameObject);
        }

        DroneTelemetry telemetryController = FindFirstObjectByType<DroneTelemetry>();
        if (telemetryController != null)
        {
            Destroy(telemetryController.gameObject);
        }

    }

    public void LoadResultsScene()
    {
        SceneManager.LoadSceneAsync("ResultsScene");
    }

    public void QuitGame()
    {
        Application.Quit();
    }

}
