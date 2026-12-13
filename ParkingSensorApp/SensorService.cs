using System;
using System.Threading.Tasks;
using Windows.UI.Xaml;

namespace ParkingSensorApp
{
    /// <summary>
    /// Simulates a parking distance sensor.
    /// HoloLens 1 has no raw IR/depth sensor API in managed C#;
    /// low-level Research Mode sensor APIs are C++ only.
    /// This service provides a timer-based simulation that emits
    /// distance readings to demonstrate the parking-assist UI.
    /// </summary>
    public class SensorService
    {
        private readonly Action<string> _statusCallback;
        private readonly DispatcherTimer _timer;
        private double _simulatedDistance = 5.0; // metres
        private bool _started;

        public SensorService(Action<string> statusCallback)
        {
            _statusCallback = statusCallback;
            _timer = new Windows.UI.Xaml.DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(500);
            _timer.Tick += async (s, e) => await OnTick();
        }

        public void Start()
        {
            try
            {
                _timer.Start();
                _started = true;
                _statusCallback?.Invoke("Sensor started, monitoring distance...");
            }
            catch (Exception ex)
            {
                _statusCallback?.Invoke($"Failed to start sensor: {ex.Message}");
            }
        }

        public void Stop()
        {
            _timer.Stop();
            _started = false;
            _statusCallback?.Invoke("Sensor stopped.");
        }

        private async Task OnTick()
        {
            // Simulate a vehicle approaching then receding
            _simulatedDistance -= 0.05;
            if (_simulatedDistance < 0.3) _simulatedDistance = 5.0;

            if (_simulatedDistance < 0.5)
            {
                _statusCallback?.Invoke($"*** OBSTACLE AT {_simulatedDistance:F2} m ***");
            }
            else if (_simulatedDistance < 1.0)
            {
                _statusCallback?.Invoke($"Caution: obstacle at {_simulatedDistance:F2} m");
            }
            else
            {
                _statusCallback?.Invoke($"Clear: {_simulatedDistance:F2} m");
            }
        }
    }
}
