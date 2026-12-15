using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

internal sealed class TelloMissionPadTracker
{
    private sealed class Pad
    {
        public Vector2 CenterCm;
        public float AngleRadians;
        public Vector2Int LastReading;
    }

    private readonly Dictionary<int, Pad> pads = new Dictionary<int, Pad>();

    public int OriginPadId { get; private set; } = -1;

    public Vector2 CorrectPosition(int id, int x, int y, string mpry,
        float relativeYawDegrees, Vector2 positionCm)
    {
        var reading = new Vector2Int(x, y);
        if (pads.TryGetValue(id, out Pad pad))
        {
            if (pad.LastReading == reading)
                return positionCm;

            pad.LastReading = reading;
            return pad.CenterCm + ToMapVector(reading, pad.AngleRadians);
        }

        pad = new Pad { LastReading = reading };
        pads.Add(id, pad);
        if (OriginPadId == -1)
        {
            // El morro se alinea con el cohete del pad de despegue.
            OriginPadId = id;
            return ToMapVector(reading, pad.AngleRadians);
        }

        pad.AngleRadians = GetPadAngle(mpry, relativeYawDegrees);
        pad.CenterCm = positionCm - ToMapVector(reading, pad.AngleRadians);
        return positionCm;
    }

    private static Vector2 ToMapVector(Vector2Int reading, float angle)
    {
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        return new Vector2(reading.x * cos + reading.y * sin,
            reading.x * sin - reading.y * cos);
    }

    private static float GetPadAngle(string mpry, float relativeYawDegrees)
    {
        string[] fields = mpry?.Split(',');
        if (fields == null || fields.Length != 3 ||
            !float.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture,
                out float padYaw) || float.IsNaN(padYaw) || float.IsInfinity(padYaw))
            return 0f;

        return (relativeYawDegrees - padYaw) * Mathf.Deg2Rad;
    }
}
