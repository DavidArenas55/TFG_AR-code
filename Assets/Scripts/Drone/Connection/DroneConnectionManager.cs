using UnityEngine;
using csDronLink;
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading.Tasks;

public class DroneConnectionManager : MonoBehaviour
{
    public static DroneConnectionManager Instance { get; private set; }

    public bool IsConnected { get; private set; } = false;
    public string LastError { get; private set; } = "";
    public ConnectionConfig.Mode Mode { get; private set; }
    public string ComPort { get; private set; }

    private Dron dron;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // Verifica que la conexión es posible sin iniciar telemetría.
    public bool Verify(ConnectionConfig.Mode mode, string comPortIfAny)
    {
        Mode = mode;
        ComPort = comPortIfAny ?? "";
        bool verified = CheckLink(mode, ComPort, out string error);
        LastError = error;
        return verified;
    }

    internal async Task<bool> VerifyAsync(ConnectionConfig.Mode mode, string port)
    {
        var (verified, error) = await Task.Run(() =>
        {
            bool ok = CheckLink(mode, port, out string message);
            return (ok, message);
        });
        Mode = mode;
        ComPort = port;
        LastError = error;
        return verified;
    }

    internal static bool CheckLink(ConnectionConfig.Mode mode, string port, out string error)
    {
        error = "";

        try
        {
            if (mode == ConnectionConfig.Mode.Simulation)
            {
                using (var tcp = new TcpClient())
                {
                    tcp.Connect("127.0.0.1", 5763);
                }
            }
            else
            {
                if (string.IsNullOrEmpty(port))
                {
                    error = "Puerto COM vacío. Escribe algo tipo COM5.";
                    return false;
                }

                if (!port.StartsWith("COM") ||
                    !int.TryParse(port.Substring(3), out _))
                {
                    error = "Invalid format. Use COM5, COM12...";
                    return false;
                }
            }

            return true;
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    public bool Connect()
    {
        Disconnect();
        LastError = "";

        try
        {
            dron = OpenLink(Mode, ComPort);
            IsConnected = true;
            return true;
        }
        catch (Exception e)
        {
            IsConnected = false;
            LastError = e.Message;
            dron = null;
            return false;
        }
    }

    internal async Task<bool> ConnectAsync()
    {
        Disconnect();
        ConnectionConfig.Mode mode = Mode;
        string port = ComPort;

        try
        {
            dron = await Task.Run(() => OpenLink(mode, port));
            IsConnected = true;
            return true;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            return false;
        }
    }

    private static Dron OpenLink(ConnectionConfig.Mode mode, string port)
    {
        var connection = new Dron();
        if (mode == ConnectionConfig.Mode.Simulation)
            connection.Conectar("simulacion", freq: 20);
        else
            connection.Conectar("produccion", port, freq: 20);

        return connection;
    }

    public void Disconnect()
    {
        StopTelemetry();
        StopBatteryTelemetry();

        IsConnected = false;
        LastError = "";
        dron = null;
    }

    private bool EnsureConnection()
    {
        if (IsConnected && dron != null)
            return true;

        Debug.LogWarning("No hay una conexión activa con el dron.");
        return false;
    }

    // TELEMETRÍA

    public void StartTelemetry(Action<byte, List<(string nombre, float valor)>> callback)
    {
        if (EnsureConnection())
            dron.EnviarDatosTelemetria(callback);
    }

    public void StartBatteryTelemetry(Action<byte, List<(string nombre, float valor)>> callback)
    {
        if (EnsureConnection())
            dron.EnviarDatosNivelBateria(callback);
    }

    public void StopTelemetry()
    {
        if (dron != null)
            dron.DetenerDatosTelemetria();
    }

    public void StopBatteryTelemetry()
    {
        if (dron != null)
            dron.DetenerDatosNivelBateria();
    }

    // CONTROL

    public void SendRC(ushort roll, ushort pitch, ushort throttle, ushort yaw)
    {
        if (EnsureConnection())
            dron.SendRC(roll, pitch, throttle, yaw);
    }

    public void TakeOff(
        int altitude,
        bool bloquear = true,
        Action<byte, object> callback = null,
        object param = null)
    {
        if (EnsureConnection())
            dron.Despegar(altitude, bloquear, callback, param);
    }

    public void SetLoiterMode()
    {
        if (EnsureConnection())
            dron.PonModoLoiter();
    }

    public void ReturnToLaunch(bool bloquear = true, Action<byte, object> callback = null, object param = null)
    {
        if (EnsureConnection())
            dron.RTL(bloquear, callback, param);
    }

    public void SmartReturnToLaunch(bool bloquear = true, Action<byte, object> callback = null, object param = null)
    {
        if (EnsureConnection())
            dron.SmartRTL(bloquear, callback, param);
    }

    public void Land(bool bloquear = true, Action<byte, object> callback = null, object param = null)
    {
        if (EnsureConnection())
            dron.Aterrizar(bloquear, callback, param);
    }

    // ESCENARIO / GEOCERCAS

    public void SetScenario(List<List<(double lat, double lon)>> scenario, Action callback = null)
    {
        if (EnsureConnection())
            dron.EstableceEscenario(scenario, callback);
    }
}
