using ArmyGeneratorMaui.Views;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class UnitCountButtonVisibilityTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void ButtonsAreShownOnlyWhenMouseIsConnected(bool hasMouse, bool expected)
    {
        Assert.Equal(expected, UnitCountButtonVisibility.ShouldShow(hasMouse));
    }
}
