using System;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml;

namespace ParkingSensorApp
{
    public sealed partial class MainPage : Page
    {
        private SensorService _sensorService;

        public MainPage()
        {
            this.InitializeComponent();
            _sensorService = new SensorService(UpdateStatus);
            _sensorService.Start();
        }

        private void UpdateStatus(string msg)
        {
            var _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                StatusText.Text = msg;
            });
        }
    }
}