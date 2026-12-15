using UnityEngine;

internal sealed class TelloPositionEstimator
{
    private const float CmPerDecimetre = 10f;
    private const double MaxIntervalSeconds = 0.5;

    private bool hasPreviousVelocity;
    private double previousTime;
    private Vector2 previousVelocity;

    public TelloPositionEstimator(int initialYawDegrees)
    {
        InitialYawDegrees = initialYawDegrees;
    }

    public int InitialYawDegrees { get; }
    public float RelativeYawDegrees { get; private set; }
    // X avanza hacia el cohete e Y apunta a la derecha.
    public Vector2 PositionCm { get; set; }
    public Vector2 IntegratedPositionCm { get; private set; }
    public double LastIntervalSeconds { get; private set; }

    public void BreakIntegration()
    {
        hasPreviousVelocity = false;
        LastIntervalSeconds = 0;
    }

    public void Update(double timeSeconds, int vgx, int vgy, int yaw)
    {
        RelativeYawDegrees = Mathf.DeltaAngle(InitialYawDegrees, yaw);
        float angle = -InitialYawDegrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        var velocity = -CmPerDecimetre * new Vector2(
            vgx * cos - vgy * sin,
            vgx * sin + vgy * cos);

        double dt = hasPreviousVelocity ? timeSeconds - previousTime : 0;
        LastIntervalSeconds = dt;
        if (hasPreviousVelocity && dt > 0 && dt <= MaxIntervalSeconds)
        {
            Vector2 displacement = (previousVelocity + velocity) * (float)(dt / 2);
            PositionCm += displacement;
            IntegratedPositionCm += displacement;
        }

        previousTime = timeSeconds;
        previousVelocity = velocity;
        hasPreviousVelocity = true;
    }
}
