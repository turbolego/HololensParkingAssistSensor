using System;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace ParkingSensorApp
{
    sealed partial class App : Application
    {
        public App()
        {
            AppLogger.Initialize();
            AppLogger.Info("Lifecycle", "Application constructor started.");
            this.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            this.InitializeComponent();
            this.Suspending += OnSuspending;
        }

        protected override void OnLaunched(Windows.ApplicationModel.Activation.LaunchActivatedEventArgs e)
        {
            AppLogger.Info("Lifecycle", $"OnLaunched started. Prelaunch={e.PrelaunchActivated}.");
            Frame rootFrame = Window.Current.Content as Frame;
            if (rootFrame == null)
            {
                rootFrame = new Frame();
                Window.Current.Content = rootFrame;
            }
            if (e.PrelaunchActivated == false)
            {
                if (rootFrame.Content == null)
                {
                    rootFrame.Navigate(typeof(MainPage), e.Arguments);
                }
                Window.Current.Activate();
            }
            AppLogger.Info("Lifecycle", $"OnLaunched completed. Page={rootFrame.Content?.GetType().Name ?? "none"}");
        }

        private void OnSuspending(object sender, Windows.ApplicationModel.SuspendingEventArgs e)
        {
            AppLogger.Info("Lifecycle", "Application suspending.");
        }

        private void OnUnhandledException(object sender, Windows.UI.Xaml.UnhandledExceptionEventArgs e)
        {
            AppLogger.Critical("UnhandledException", "An unhandled XAML application exception occurred.", e.Exception);
        }

        private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            AppLogger.Error("UnobservedTaskException", "An unobserved task exception occurred.", e.Exception);
        }
    }
}
