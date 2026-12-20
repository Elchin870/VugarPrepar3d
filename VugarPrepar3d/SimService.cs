using System;
using System.Runtime.InteropServices;
using LockheedMartin.Prepar3D.SimConnect;

namespace VugarPrepar3d
{
    public class WeatherData
    {
        public double WindSpeedKt, WindDirDeg, TempC, QnhHpa, VisibilityM, PrecipMask, InCloud, AltitudeFt;
        public bool IsSnow => ((int)PrecipMask & 8) != 0;
        public bool IsRain => ((int)PrecipMask & 4) != 0;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct WeatherStruct
    {
        public double WindSpeed, WindDir, Temp, Qnh, Vis, Precip, InCloud, Alt;
    }

    enum DEFS { Weather }
    enum REQS { Weather }

    /// <summary>Thin wrapper around SimConnect. Call Receive() from the form's WndProc.</summary>
    public class SimService : IDisposable
    {
        public const int WM_USER_SIMCONNECT = 0x0402;

        SimConnect _sc;
        public bool IsConnected { get; private set; }

        public event Action Connected;
        public event Action Disconnected;
        public event Action<WeatherData> WeatherReceived;

        public bool TryConnect(IntPtr hwnd)
        {
            if (IsConnected) return true;
            try
            {
                _sc = new SimConnect("P3D Weather Voice", hwnd, WM_USER_SIMCONNECT, null, 0);
                _sc.OnRecvOpen += (s, d) => { IsConnected = true; Connected?.Invoke(); };
                _sc.OnRecvQuit += (s, d) => Close();
                _sc.OnRecvException += (s, d) => { };
                _sc.OnRecvSimobjectData += OnData;

                Add("AMBIENT WIND VELOCITY", "knots");
                Add("AMBIENT WIND DIRECTION", "degrees");
                Add("AMBIENT TEMPERATURE", "celsius");
                Add("SEA LEVEL PRESSURE", "millibars");
                Add("AMBIENT VISIBILITY", "meters");
                Add("AMBIENT PRECIP STATE", "mask");
                Add("AMBIENT IN CLOUD", "bool");
                Add("PLANE ALTITUDE", "feet");
                _sc.RegisterDataDefineStruct<WeatherStruct>(DEFS.Weather);

                _sc.RequestDataOnSimObject(REQS.Weather, DEFS.Weather, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                    SIMCONNECT_PERIOD.SECOND, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 0, 0);
                return true;
            }
            catch (COMException)
            {
                _sc = null;     // simulator not running yet
                return false;
            }
        }

        void Add(string name, string unit) =>
            _sc.AddToDataDefinition(DEFS.Weather, name, unit, SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);

        void OnData(SimConnect sender, SIMCONNECT_RECV_SIMOBJECT_DATA data)
        {
            if (data.dwRequestID != (uint)REQS.Weather) return;
            var w = (WeatherStruct)data.dwData[0];
            WeatherReceived?.Invoke(new WeatherData
            {
                WindSpeedKt = w.WindSpeed,
                WindDirDeg = w.WindDir,
                TempC = w.Temp,
                QnhHpa = w.Qnh,
                VisibilityM = w.Vis,
                PrecipMask = w.Precip,
                InCloud = w.InCloud,
                AltitudeFt = w.Alt
            });
        }

        public void Receive()
        {
            try { _sc?.ReceiveMessage(); } catch (COMException) { Close(); }
        }

        void Close()
        {
            bool was = IsConnected;
            IsConnected = false;
            try { _sc?.Dispose(); } catch { }
            _sc = null;
            if (was) Disconnected?.Invoke();
        }

        public void Dispose() => Close();
    }
}