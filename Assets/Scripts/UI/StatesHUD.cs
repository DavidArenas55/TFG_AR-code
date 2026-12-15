using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements.Experimental;

public class StatesHUD : MonoBehaviour
{
    [Header("References")]
    public VirtualDroneTelemetry drone;

    [Header("UI Texts (Legacy)")]
    public Text telemetryText;  
    public Text batteryText;   
    public Text flightModeText;

    private TelloTelemetry telloTelemetry;
    private float nextTelloLookup;

    void Start()
    {
        if (!drone)
            drone = FindFirstObjectByType<VirtualDroneTelemetry>();

        if (!telemetryText || !batteryText || !flightModeText)
            Debug.LogWarning("TelemetryHUD: Asigna telemetryTextLeft, batteryTextRight y flightModeText en el Inspector.");

        if (telemetryText && ConnectionConfig.SelectedDrone == ConnectionConfig.DroneType.Tello)
            telemetryText.alignment = TextAnchor.MiddleLeft;
    }

    void Update()
    {
        if (drone == null) return;

        float voltage = drone.GetBatteryVoltage_V();
        float current = drone.GetBatteryCurrent_A();
        float remaining = drone.GetBatteryRemaining_pct();
        string mode = drone.GetFlightMode();
        string armStatus = drone.GetArmStatus();


        if (telemetryText)
        {
            if (ConnectionConfig.SelectedDrone == ConnectionConfig.DroneType.GPS)
            {
                var (_, _, alt, heading) = drone.GetCurrentGPS();

                telemetryText.text =
                    $"ALT: {alt:0.0000} m\n" +
                    $"HDG: {heading:0.00}°";
            }
            else
            {
                UpdateTelloText();
            }
        }

        if (batteryText)
        {
            string voltText = voltage < 0f ? "--" : $"{voltage:0.00} V";
            string currText = current < 0f ? "--" : $"{current:0.00} A";
            string remText = remaining < 0f ? "--" : $"{remaining:0}%";

            batteryText.text = $"{voltText} | {currText} | {remText}";
        }

        if (flightModeText)
        {
            flightModeText.text = 
                $"Flight Mode: {mode} \n"+
                $"Status: {armStatus}";
        }

    }

    private void UpdateTelloText()
    {
        if (!telloTelemetry && Time.unscaledTime >= nextTelloLookup)
        {
            telloTelemetry = FindFirstObjectByType<TelloTelemetry>();
            nextTelloLookup = Time.unscaledTime + 0.5f;
        }

        (float? height, float? heading, Vector3 position) = telloTelemetry
            ? telloTelemetry.GetHudTelemetry()
            : (null, null, default);

        string altitudeText = height.HasValue ? $"{height.Value:0.00} m" : "--";
        string headingText = heading.HasValue ? $"{heading.Value:0.0}°" : "--";
        string x = heading.HasValue ? $"{position.x:0.00}" : "--";
        string y = height.HasValue ? $"{position.y:0.00}" : "--";
        string z = heading.HasValue ? $"{position.z:0.00}" : "--";
        telemetryText.text = $"ALT {altitudeText}   HDG {headingText}\nPAD   X {x}   Y {y}   Z {z} m";
    }
}
