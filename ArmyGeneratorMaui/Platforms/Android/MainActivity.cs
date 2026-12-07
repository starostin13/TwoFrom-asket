using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Hardware.Input;
using Android.OS;
using Android.Views;

namespace ArmyGeneratorMaui
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity, InputManager.IInputDeviceListener
    {
        private InputManager inputManager;

        public event EventHandler MouseAvailabilityChanged;

        public bool IsMouseConnected
        {
            get
            {
                foreach (var deviceId in InputDevice.GetDeviceIds())
                {
                    var device = InputDevice.GetDevice(deviceId);
                    if (device != null &&
                        (device.SupportsSource(InputSourceType.Mouse) ||
                         (OperatingSystem.IsAndroidVersionAtLeast(26) &&
                          device.SupportsSource(InputSourceType.MouseRelative))))
                        return true;
                }

                return false;
            }
        }

        protected override void OnStart()
        {
            base.OnStart();
            inputManager = GetSystemService(Context.InputService) as InputManager;
            inputManager?.RegisterInputDeviceListener(this, null);
            MouseAvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnStop()
        {
            inputManager?.UnregisterInputDeviceListener(this);
            inputManager = null;
            base.OnStop();
        }

        public void OnInputDeviceAdded(int deviceId) => MouseAvailabilityChanged?.Invoke(this, EventArgs.Empty);

        public void OnInputDeviceChanged(int deviceId) => MouseAvailabilityChanged?.Invoke(this, EventArgs.Empty);

        public void OnInputDeviceRemoved(int deviceId) => MouseAvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }
}