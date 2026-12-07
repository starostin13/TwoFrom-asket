#if WINDOWS
using Windows.Devices.Input;
#endif

namespace ArmyGeneratorMaui.Views;

public partial class FactionView : ContentView
{
    public static readonly BindableProperty ShowCountButtonsProperty = BindableProperty.Create(
        nameof(ShowCountButtons), typeof(bool), typeof(FactionView), false);

    public bool ShowCountButtons
    {
        get => (bool)GetValue(ShowCountButtonsProperty);
        private set => SetValue(ShowCountButtonsProperty, value);
    }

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
        UpdateCountButtonVisibility();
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

    private void OnViewSizeChanged(object sender, EventArgs e) => UpdateCountButtonVisibility();

#if ANDROID
    private void OnMouseAvailabilityChanged(object sender, EventArgs e) => UpdateCountButtonVisibility();
#endif

    private void UpdateCountButtonVisibility()
    {
#if WINDOWS
        var hasMouse = new MouseCapabilities().MousePresent != 0;
        ShowCountButtons = UnitCountButtonVisibility.ShouldShow(hasMouse);
#elif ANDROID
        ShowCountButtons = activity != null &&
                           UnitCountButtonVisibility.ShouldShow(activity.IsMouseConnected);
#endif
    }

	private void OnUnitSwiped(object sender, SwipedEventArgs e)
	{
        if (ShowCountButtons)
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