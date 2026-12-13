using Windows.ApplicationModel.Core;
using Windows.UI.Xaml;

namespace ParkingSensorApp
{
    internal sealed class AppViewSource : CoreApplicationViewSource
    {
        protected override Application ApplicationFactory()
        {
            return new App();
        }
    }
}
