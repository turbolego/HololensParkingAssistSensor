using System;
using Windows.Perception.Spatial;
using Windows.Perception.Spatial.Preview;
using Windows.UI.Core;

namespace ParkingSensorApp
{
    public class SensorService
    {
        private readonly Action<string> _statusCallback;
        private SpatialSurfaceObserver _observer;
        private uint _updateCount = 0;

        public SensorService(Action<string> statusCallback)
        {
            _statusCallback = statusCallback;
        }

        public void Start()
        {
            try
            {
                _observer = new SpatialSurfaceObserver();
                _observer.ObservedSurfacesChanged += Observer_ObservedSurfacesChanged;
                _statusCallback?.Invoke("Sensor started, observing surfaces...");
            }
            catch (Exception ex)
            {
                _statusCallback?.Invoke($"Failed to start sensor: {ex.Message}");
            }
        }

        private void Observer_ObservedSurfacesChanged(SpatialSurfaceObserver sender, object args)
        {
            // Simple logic: count observed surfaces as proxy for distance
            var surfaces = sender.GetObservedSurfaces();
            _updateCount++;
            // If any surface within ~0.5m, warn
            foreach (var kvp in surfaces)
            {
                var mesh = kvp.Value.TryGetLatestMeshAsync().AsTask().Result;
                if (mesh != null)
                {
                    // Rough distance estimate using mesh bounds centroid
                    var bounds = mesh.Bounds;
                    var center = bounds.Center;
                    var distance = Math.Sqrt(center.X * center.X + center.Y * center.Y + center.Z * center.Z);
                    if (distance < 0.5)
                    {
                        _statusCallback?.Invoke($"Obstacle detected at {distance:F2} m");
                        return;
                    }
                }
            }
            _statusCallback?.Invoke($"No close obstacle (update {_updateCount})");
        }
    }
}