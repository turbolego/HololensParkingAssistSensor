using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace ParkingSensorApp
{
    public sealed partial class MainPage : Page
    {
        private SensorService _sensorService;
        private IReadOnlyList<Vector2> _latestPointCloud = new List<Vector2>();

        public MainPage()
        {
            this.InitializeComponent();
            PointCloudCanvas.SizeChanged += (sender, args) => RenderPointCloud();
            _sensorService = new SensorService(UpdateStatus, UpdatePointCloud);
            _sensorService.Start();
        }

        private void UpdateStatus(string msg)
        {
            var _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                StatusText.Text = msg;
            });
        }

        private void UpdatePointCloud(IReadOnlyList<Vector2> points)
        {
            var _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                _latestPointCloud = points;
                RenderPointCloud();
            });
        }

        private void RenderPointCloud()
        {
            var width = PointCloudCanvas.ActualWidth;
            var height = PointCloudCanvas.ActualHeight;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            var points = new GeometryGroup();
            foreach (var normalizedPoint in _latestPointCloud)
            {
                points.Children.Add(new EllipseGeometry
                {
                    Center = new Point(normalizedPoint.X * width, normalizedPoint.Y * height),
                    RadiusX = 3,
                    RadiusY = 3
                });
            }

            PointCloudPath.Width = width;
            PointCloudPath.Height = height;
            PointCloudPath.Data = points;
            PointCountText.Text = $"{_latestPointCloud.Count} mapped point(s) in view";
        }
    }
}