#if WINDOWS
using Windows.Devices.Input;
#endif

namespace ArmyGeneratorMaui.Views;

public partial class FactionView : ContentView
{
    private bool hasMouse;

#if ANDROID
    private MainActivity activity;
#endif

	public FactionView()
	{
		InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnViewSizeChanged;
	}

    private void OnLoaded(object sender, EventArgs e)
    {
#if ANDROID
        activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity as MainActivity;
        if (activity != null)
            activity.MouseAvailabilityChanged += OnMouseAvailabilityChanged;
#endif
        UpdateMouseAvailability();
    }

    private void OnUnloaded(object sender, EventArgs e)
    {
#if ANDROID
        if (activity != null)
        {
            activity.MouseAvailabilityChanged -= OnMouseAvailabilityChanged;
            activity = null;
        }
#endif
    }

	private void OnViewSizeChanged(object sender, EventArgs e) => UpdateMouseAvailability();

#if ANDROID
	private void OnMouseAvailabilityChanged(object sender, EventArgs e) => UpdateMouseAvailability();
#endif

	private void UpdateMouseAvailability()
	{
#if WINDOWS
		hasMouse = new MouseCapabilities().MousePresent != 0;
#elif ANDROID
		hasMouse = activity != null && activity.IsMouseConnected;
#endif
	}

	private void OnUnitSwiped(object sender, SwipedEventArgs e)
	{
		if (hasMouse)
			return;

		var unit = (Unit)((BindableObject)sender).BindingContext;
		if (e.Direction == SwipeDirection.Left)
			unit.IncreaseAvailableCount();
		else if (e.Direction == SwipeDirection.Right)
			unit.DecreaseAvailableCount();
	}

	private void IncreaseCount(object sender, EventArgs e)
	{
		((Unit)((BindableObject)sender).BindingContext).IncreaseAvailableCount();
	}

	private void DecreaseCount(object sender, EventArgs e)
	{
		((Unit)((BindableObject)sender).BindingContext).DecreaseAvailableCount();
	}
}