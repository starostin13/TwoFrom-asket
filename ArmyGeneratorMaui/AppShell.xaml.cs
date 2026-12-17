namespace ArmyGeneratorMaui
{
    public partial class AppShell : Shell
    {
        internal const string RosterSelectionRoute = "roster-selection";

        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(RosterSelectionRoute, typeof(Views.RosterSelectionView));
        }
    }
}