using System.Xml.Linq;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class UnitCountButtonVisibilityTests
{
    [Theory]
    [InlineData("DecreaseCount", "Decrease available count")]
    [InlineData("IncreaseCount", "Increase available count")]
    public void CountButtons_AreAlwaysVisibleAndAccessible(string handler, string description)
    {
        var view = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "FactionView.xaml"));
        XNamespace maui = "http://schemas.microsoft.com/dotnet/2021/maui";
        var button = Assert.Single(view.Descendants(maui + "Button"),
            element => (string?)element.Attribute("Clicked") == handler);

        Assert.Null(button.Attribute("IsVisible"));
        Assert.Null(button.Attribute("IsEnabled"));
        Assert.Equal(description, (string?)button.Attribute("SemanticProperties.Description"));
    }
}
