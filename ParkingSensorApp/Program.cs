using System;
using Windows.ApplicationModel.Core;

namespace ParkingSensorApp
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            var app = new App();
            CoreApplication.Run(new AppViewSource());
        }
    }
}
