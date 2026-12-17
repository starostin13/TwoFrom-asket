using System.Numerics;
using ArmyGeneratorMaui;
using UnitRosterGenerator;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class SubsequentUnitCostTests
{
    private const string Page = """
        <main><div><h3>UNITS</h3><div>
          <div><div>VARIABLE SQUAD</div>
            <div><div>YOUR 1ST UNIT COSTS</div><ul>
              <li><span>5 models</span><span>100 pts</span></li>
              <li><span>10 models</span><span>200 pts</span></li>
            </ul></div>
            <div><div>YOUR 2ND + UNIT COSTS</div><ul>
              <li><span>5 models</span><span>60 pts</span></li>
              <li><span>10 models</span><span>120 pts</span></li>
            </ul></div>
          </div>
          <div><div>FIXED SQUAD</div>
            <div><div>YOUR UNIT COSTS</div><ul><li><span>3 models</span><span>90 pts</span></li></ul></div>
            <div><div>YOUR 2ND + UNIT COSTS</div><ul><li><span>3 models</span><span>70 pts</span></li></ul></div>
          </div>
          <div><div>NO DISCOUNT</div>
            <div><div>YOUR UNIT COSTS</div><ul><li><span>1 model</span><span>30 pts</span></li></ul></div>
          </div>
        </div></div></main>
        """;

    [Fact]
    public void ParserPreservesSubsequentPricesAndFixedUnitRepresentation()
    {
        var data = GameDataJson.Deserialize(MunitorumParser.ParseFactionJson(Page))!;
        var variable = data.Units.Single(u => u.Name == "Variable Squad");
        Assert.Equal(100, variable.ModelCosts![5]);
        Assert.Equal(200, variable.ModelCosts[10]);
        Assert.Equal(60, variable.SubsequentModelCosts![5]);
        Assert.Equal(120, variable.SubsequentModelCosts[10]);
        var fixedUnit = data.Units.Single(u => u.Name == "Fixed Squad");
        Assert.Equal(1, fixedUnit.MinModels);
        Assert.Equal(90, fixedUnit.Experience[0].BaseCost);
        Assert.Equal(70, fixedUnit.SubsequentModelCosts![1]);
        Assert.Null(data.Units.Single(u => u.Name == "No Discount").SubsequentModelCosts);
    }

    [Fact]
    public void ParserRecognizesFirstAndSubsequentPricesRegardlessOfBlockOrder()
    {
        const string html = """
            <main><div><h3>UNITS</h3><div><div><div>SQUAD</div>
              <div><div>YOUR 2ND + UNIT COSTS</div><ul><li><span>1 model</span><span>50 pts</span></li></ul></div>
              <div><div>YOUR 1ST UNIT COSTS</div><ul><li><span>1 model</span><span>100 pts</span></li></ul></div>
            </div></div></div></main>
            """;
        var unit = Assert.Single(GameDataJson.Deserialize(MunitorumParser.ParseFactionJson(html))!.Units);
        Assert.Equal(100, unit.Experience[0].BaseCost);
        Assert.Equal(50, unit.SubsequentModelCosts![1]);
    }

    [Fact]
    public void ParserPreservesDpDetachmentsWithoutEnhancementRows()
    {
        const string html = """
            <main>
              <div><h3>DETACHMENTS</h3><div>
                <div><div><span>NO ENHANCEMENTS</span><span>2 DP</span></div></div>
                <div><div><span>EMPTY ENHANCEMENTS</span><span>1DP</span></div>
                  <div><div>ENHANCEMENTS</div><ul></ul></div></div>
                <div><div><span>NOT A DETACHMENT</span><span>OTHER</span></div></div>
              </div></div>
              <div><h3>UNITS</h3><div><div><div>UNIT</div>
                <div><div>YOUR UNIT COSTS</div><ul><li><span>1 model</span><span>30 pts</span></li></ul></div>
              </div></div></div>
            </main>
            """;
        var data = GameDataJson.Deserialize(MunitorumParser.ParseFactionJson(html))!;
        Assert.Equal(2, data.Detachments.Count);
        var first = data.Detachments.Single(d => d.Name == "No Enhancements");
        Assert.Equal(2, first.DP);
        Assert.Empty(first.Upgrades);
        var second = data.Detachments.Single(d => d.Name == "Empty Enhancements");
        Assert.Equal(1, second.DP);
        Assert.Empty(second.Upgrades);
    }

    [Fact]
    public void ConfigurationPricesCopiesByModelCountAndKeepsEquipmentCosts()
    {
        var unit = GameDataJson.Deserialize(MunitorumParser.ParseFactionJson(Page))!.Units.Single(u => u.Name == "Variable Squad");
        unit.Weapons = new() { new Weapon { Name = "Gun", Cost = 7 } };
        var variant = unit.ResolveVariant(null);
        UnitConfiguration Make(int models, int previous) => new(
            unit, variant, models, unit.Experience[0], new() { ["Gun"] = 2 }, new(), false, null, previous);

        Assert.Equal(114, Make(5, 0).TotalCost);
        Assert.Equal(74, Make(5, 1).TotalCost);
        Assert.Equal(134, Make(10, 2).TotalCost);
        unit.SubsequentModelCosts!.Remove(10);
        Assert.Equal(214, Make(10, 1).TotalCost);
    }

    [Fact]
    public void VariantCanOverrideSubsequentPricesAndOtherwiseInheritsUnitPrices()
    {
        var unit = new Unit
        {
            Name = "Unit", MinModels = 1, MaxModels = 1,
            Experience = new() { new() { Level = "Regular", BaseCost = 100 } },
            SubsequentModelCosts = new() { [1] = 60 },
            Variants = new() { new() { Name = "A" }, new() { Name = "B", SubsequentModelCosts = new() { [1] = 40 } } }
        };
        int Cost(string variant) => new UnitConfiguration(unit, unit.ResolveVariant(variant), 1,
            unit.Experience[0], new(), new(), false, null, 1).TotalCost;
        Assert.Equal(60, Cost("A"));
        Assert.Equal(40, Cost("B"));
    }

    [Fact]
    public void BuilderUsesRosterCopyCountForBudgetAndFinalTotal()
    {
        var unit = GameDataJson.Deserialize(MunitorumParser.ParseFactionJson(Page))!.Units.Single(u => u.Name == "Fixed Squad");
        var roster = RandomRosterBuilder.BuildRandomRoster(new() { unit }, new() { new Detach { Name = "Test" } }, 230,
            limits: new UnitsLimits(Array.Empty<UnitLimit>()),
            unitCounts: new Dictionary<string, BigInteger> { [unit.Name] = 3 });
        Assert.Equal(new[] { 90, 70, 70 }, roster.UnitConfigurations.Select(c => c.TotalCost));
        Assert.Equal(230, roster.CalculateTotalCost());
    }
}
