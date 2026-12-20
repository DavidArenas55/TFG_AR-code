using System;
using System.Collections;
using System.Net.Http;
using System.Threading.Tasks;
using UnityEngine;

public class TelloTelemetry : MonoBehaviour
{
    private const string TelemetryUrl = "http://127.0.0.1:8765/telemetry";

    [Serializable]
    private class Sample
    {
        public int sequence;
        public double timeSeconds;
        public bool hasMotion;
        public int vgx;
        public int vgy;
        public int yaw;
        public bool hasHeight;
        public int h;
        public bool hasPad;
        public int mid;
        public int x;
        public int y;
        public string mpry;
        public int flightId;
        public int takeoffYaw;
    }

    [Serializable]
    private class Batch
    {
        public string padStatus;
        public string joystickStatus;
        public JoystickAlert[] joystickAlerts;
        public int[] joystickOrder;
        public Sample[] samples;
    }

    [Serializable]
    private class JoystickAlert
    {
        public int id;
        public string severity;
        public string message;
    }

    [SerializeField] private string status = "Esperando telemetría";
    [SerializeField] private string padStatus;
    [SerializeField] private string joystickStatus;
    [SerializeField] private int[] joystickOrder;
    [SerializeField] private Sample latestSample;
    [SerializeField] private int originPadId = -1;
    [SerializeField] private Vector2 estimatedPositionCm;
    [SerializeField] private Vector2 sdkIntegratedPositionCm;
    [SerializeField] private double sdkIntervalSeconds;
    [SerializeField] private int sdkHeightCm;
    [SerializeField] private Vector3 rigTargetPosition;
    [SerializeField] private float relativeYawDegrees;
    [SerializeField] private float lastCorrectionCm;

    private TelloMissionPadTracker pads = new TelloMissionPadTracker();
    private bool hasHeight;
    private int flightId;
    private TelloPositionEstimator estimator;
    private VirtualDroneTelemetry rig;
    private Vector3 sceneOrigin;
    private Quaternion sceneRotation;
    private Quaternion sceneHeading;
    private Coroutine receiveLoop;

    // Ejes Unity relativos al pad inicial: derecha, arriba, adelante.
    private Vector3 PadPositionMeters =>
        new Vector3(estimatedPositionCm.y, sdkHeightCm, estimatedPositionCm.x) / 100f;

    public (float? heightMeters, float? headingDegrees, Vector3 padPositionMeters) GetHudTelemetry()
    {
        if (status != "Recibiendo telemetría")
            return (null, null, default);

        return (hasHeight ? sdkHeightCm / 100f : null,
            originPadId >= 0 ? Mathf.Repeat(relativeYawDegrees, 360f) : null,
            PadPositionMeters);
    }

    public void StartReceiving(HttpClient client)
    {
        rig = FindFirstObjectByType<VirtualDroneTelemetry>();
        if (rig != null)
        {
            sceneOrigin = rig.TakeoffPose.position;
            sceneRotation = rig.TakeoffPose.rotation;
            sceneHeading = Quaternion.Euler(0, sceneRotation.eulerAngles.y, 0);
        }
        else
        {
            Debug.LogWarning("Tello: no se encontró el rig para aplicar la pose.", this);
        }

        receiveLoop = StartCoroutine(ReceiveSamples(client));
    }

    public void StopReceiving()
    {
        if (receiveLoop == null)
            return;

        StopCoroutine(receiveLoop);
        receiveLoop = null;
    }

    private void OnDisable()
    {
        StopReceiving();
    }

    private IEnumerator ReceiveSamples(HttpClient client)
    {
        var interval = new WaitForSecondsRealtime(0.1f);
        int sequence = 0;
        int lastAlertId = 0;
        double lastSampleTime = Time.realtimeSinceStartupAsDouble;
        bool telemetryInterrupted = false;

        while (true)
        {
            Task<string> request = client.GetStringAsync($"{TelemetryUrl}?after={sequence}");
            while (!request.IsCompleted)
                yield return null;

            if (request.Status == TaskStatus.RanToCompletion)
            {
                Batch batch = JsonUtility.FromJson<Batch>(request.Result);
                if (batch != null)
                {
                    if (joystickStatus != batch.joystickStatus)
                    {
                        joystickStatus = batch.joystickStatus;
                        Debug.Log($"Tello: {joystickStatus}", this);
                    }
                    foreach (JoystickAlert alert in batch.joystickAlerts ?? Array.Empty<JoystickAlert>())
                    {
                        if (alert.id <= lastAlertId)
                            continue;

                        lastAlertId = alert.id;
                        var kind = alert.severity == "error" ? NotificationKind.Error : NotificationKind.Warning;
                        UIManager.Instance?.ShowFlightAlert(alert.message, kind);
                    }
                    joystickOrder = batch.joystickOrder;

                    if (padStatus != batch.padStatus)
                    {
                        padStatus = batch.padStatus;
                        Debug.Log($"Tello: {padStatus}", this);
                    }

                    foreach (Sample sample in batch.samples ?? Array.Empty<Sample>())
                    {
                        if (sample.sequence <= sequence)
                            continue;

                        if (sequence > 0 && sample.sequence != sequence + 1)
                            Debug.LogWarning("Tello: faltan muestras de telemetría.", this);

                        ShowSample(sample);
                        UpdatePose(sample);
                        sequence = sample.sequence;
                        lastSampleTime = Time.realtimeSinceStartupAsDouble;
                    }
                }

                status = Time.realtimeSinceStartupAsDouble - lastSampleTime >= 1
                    ? "Sin muestras recientes"
                    : sequence == 0 ? "Esperando telemetría" : "Recibiendo telemetría";
            }
            else
            {
                _ = request.Exception;
                status = "Telemetría no disponible";
            }

            bool interrupted = Time.realtimeSinceStartupAsDouble - lastSampleTime >= 3;
            if (interrupted && !telemetryInterrupted)
                UIManager.Instance?.ShowFlightAlert(sequence == 0 ? "No se recibe telemetría del Tello."
                    : "Telemetría del Tello interrumpida.", NotificationKind.Error);
            telemetryInterrupted = interrupted;

            yield return interval;
        }
    }

    private void UpdatePose(Sample sample)
    {
        if (sample.flightId != flightId)
        {
            flightId = sample.flightId;
            estimator = null;
            pads = new TelloMissionPadTracker();
            originPadId = -1;
            estimatedPositionCm = Vector2.zero;
            sdkIntegratedPositionCm = Vector2.zero;
            sdkIntervalSeconds = 0;
            relativeYawDegrees = 0f;
            lastCorrectionCm = 0f;
        }

        if (sample.hasHeight)
        {
            hasHeight = true;
            sdkHeightCm = sample.h;
        }

        UpdateHorizontalPose(sample);

        if (rig == null)
            return;

        rigTargetPosition = sceneOrigin + sceneHeading * PadPositionMeters;
        Quaternion rotation = Quaternion.Euler(0, relativeYawDegrees, 0) * sceneRotation;
        rig.SetUnityPose(rigTargetPosition, rotation, immediate: true);
    }

    private void UpdateHorizontalPose(Sample sample)
    {
        if (!sample.hasMotion)
        {
            estimator?.BreakIntegration();
            sdkIntervalSeconds = 0;
            return;
        }

        if (estimator == null)
        {
            if (!sample.hasPad)
                return;

            int yaw = flightId > 0 ? sample.takeoffYaw : sample.yaw;
            estimator = new TelloPositionEstimator(yaw);
            Debug.Log($"Tello: origen en el Mission Pad {sample.mid}, yaw inicial {yaw}°.", this);
        }

        estimator.Update(sample.timeSeconds, sample.vgx, sample.vgy, sample.yaw);
        if (sample.hasPad)
        {
            Vector2 integratedPosition = estimator.PositionCm;
            Vector2 correctedPosition = pads.CorrectPosition(sample.mid, sample.x, sample.y,
                sample.mpry, estimator.RelativeYawDegrees, integratedPosition);
            estimator.PositionCm = correctedPosition;
            if (correctedPosition != integratedPosition)
                lastCorrectionCm = Vector2.Distance(correctedPosition, integratedPosition);
        }

        originPadId = pads.OriginPadId;
        estimatedPositionCm = estimator.PositionCm;
        sdkIntegratedPositionCm = estimator.IntegratedPositionCm;
        sdkIntervalSeconds = estimator.LastIntervalSeconds;
        relativeYawDegrees = estimator.RelativeYawDegrees;
    }

    private void ShowSample(Sample sample)
    {
        int previousPad = latestSample != null && latestSample.hasPad ? latestSample.mid : -1;
        int currentPad = sample.hasPad ? sample.mid : -1;
        latestSample = sample;

        if (currentPad == previousPad)
            return;

        if (sample.hasPad)
            Debug.Log($"Tello: pad {sample.mid}, X={sample.x} cm, Y={sample.y} cm, mpry={sample.mpry}", this);
        else
            Debug.Log($"Tello: pad {previousPad} fuera de detección.", this);
    }
}
