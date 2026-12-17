using System.IO;
using System.Linq;
using System.Text.Json;
using UnitRosterGenerator;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class GameDataJsonTests
{
    [Fact]
    public void GreyKnights_PreservesDataAndShowsMinimumModelCost()
    {
        var json = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "GreyKnights copy.json"));
        var data = GameDataJson.Deserialize(json);
        Assert.NotNull(data);
        var terminators = data.Units.Single(u => u.Name == "Brotherhood Terminator Squad");
        var preview = JsonFactionPreview.Create(data).Single(u => u.Name == terminators.Name);

        Assert.Equal(150, preview.Price);
        Assert.Equal(380, terminators.ModelCosts![10]);
        Assert.NotEmpty(data.Detachments);
        Assert.Contains(data.Units, u => u.Name == "Brother-Captain" && u.Lead!.Contains(terminators.Name));
    }

    [Fact]
    public void Preview_UsesVariantsExperienceAndLead()
    {
        const string json = """
            {"Units":[{"Name":"Squad","MinModels":1,"MaxModels":2,
            "Experience":[{"Level":"Regular","BaseCost":30}],"Lead":["Troops"],
            "Variants":[{"Name":"Veterans","ModelCosts":{"2":55,"4":90}}]}],"Detachments":[]}
            """;
        var preview = Assert.Single(JsonFactionPreview.Create(GameDataJson.Deserialize(json)));
        Assert.Equal("Squad (Veterans)", preview.Name);
        Assert.Equal(55, preview.Price);
        Assert.Equal(new[] { "Troops" }, preview.Lead);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"Units\":[]}")]
    [InlineData("{\"Units\":null}")]
    [InlineData("{\"Units\":[],,}")]
    public void Preview_RejectsInvalidFactionJson(string json)
    {
        Assert.ThrowsAny<JsonException>(() => JsonFactionPreview.Create(GameDataJson.Deserialize(json)));
    }

    [Fact]
    public void Preview_RejectsEmptyModelCosts()
    {
        const string json = "{\"Units\":[{\"Name\":\"Squad\",\"ModelCosts\":{}}]}";
        Assert.Throws<JsonException>(() => JsonFactionPreview.Create(GameDataJson.Deserialize(json)));
    }

    [Theory]
    [InlineData("[null]")]
    [InlineData("[{\"Name\":\"Detachment\",\"Upgrades\":null}]")]
    [InlineData("[{\"Name\":\"Detachment\",\"Upgrades\":[null]}]")]
    public void Preview_RejectsInvalidDetachments(string detachments)
    {
        var json = "{\"Units\":[{\"Name\":\"Squad\"}],\"Detachments\":" + detachments + "}";
        Assert.Throws<JsonException>(() => JsonFactionPreview.Create(GameDataJson.Deserialize(json)));
    }
}
