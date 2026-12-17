using System.IO;
using System.Linq;
using System.Text.Json;
using ArmyGeneratorMaui;
using UnitRosterGenerator;
using Xunit;

namespace UnitRosterGenerator.Tests;

public class MunitorumParserTests
{
    private const string FactionPage = """
        <html><body><main>
        <h1>GREY KNIGHTS</h1>
        <div><h3>DETACHMENTS</h3><div>
          <div><div><span>ARGENT ASSAULT</span><span>1DP</span></div><div>PRIORITY ASSETS</div>
            <div><div>ENHANCEMENTS</div><ul><li><div><span>Psychic Celerity</span><span>15 pts</span></div></li></ul></div></div>
        </div></div>
        <div hidden id="S:1"><div><h3>UNITS</h3><div><div>
          <div><template id="P:3"></template><div><div>YOUR UNIT COSTS</div><ul><li><span>1 model</span><template id="P:4"></template></li></ul></div>
            <div><div><span>LEADER</span></div><span>BROTHERHOOD TERMINATOR SQUAD</span></div></div>
          <template id="P:e"></template>
        </div></div></div></div>
        <div hidden id="S:e"><div><template id="P:23"></template><div><div>YOUR UNIT COSTS</div><ul>
          <li><span>5 models</span><template id="P:24"></template></li><li><span>10 models</span><template id="P:25"></template></li></ul></div>
          <div><div><span>WARGEAR OPTIONS</span><img/></div><div><ul><li><span>per Psycannon</span><template id="P:28"></template></li></ul></div></div></div></div>
        <script>$RS=function(a,b){};$RS("S:e","P:e")</script>
        <div hidden id="S:3"><div>BROTHER-CAPTAIN</div></div><script>$RS("S:3","P:3")</script>
        <div hidden id="S:23"><div>BROTHERHOOD TERMINATOR SQUAD</div></div><script>$RS("S:23","P:23")</script>
        <div hidden id="S:4"><span>100 pts</span></div><script>$RS("S:4","P:4")</script>
        <div hidden id="S:24"><span>185 pts</span></div><script>$RS("S:24","P:24")</script>
        <div hidden id="S:25"><span>380 pts</span></div><script>$RS("S:25","P:25")</script>
        <div hidden id="S:28"><span>5 pts</span></div><script>$RS("S:28","P:28")</script>
        </main></body></html>
        """;

    [Fact]
    public void ParseFactionJson_ResolvesStreamedChunksIntoUnitsAndDetachments()
    {
        var json = MunitorumParser.ParseFactionJson(FactionPage);
        var data = GameDataJson.Deserialize(json)!;

        var captain = data.Units.Single(u => u.Name == "Brother-Captain");
        Assert.Equal(100, captain.Experience[0].BaseCost);
        Assert.Equal(new[] { "Brotherhood Terminator Squad" }, captain.Lead);

        var terminators = data.Units.Single(u => u.Name == "Brotherhood Terminator Squad");
        Assert.Equal(380, terminators.ModelCosts![10]);
        Assert.Equal(185, terminators.ModelCosts[5]);
        var weapon = Assert.Single(terminators.Weapons!);
        Assert.Equal("Psycannon", weapon.Name);
        Assert.Equal(5, weapon.Cost);
        Assert.Equal(-1, weapon.MaxCount);

        var detachment = Assert.Single(data.Detachments);
        Assert.Equal("Argent Assault", detachment.Name);
        Assert.Equal(15, detachment.Upgrades.Single(u => u.Name == "Psychic Celerity").Cost);
    }

    [Fact]
    public void ParseFactionLinks_ReadsNamesAndAbsoluteUrls()
    {
        const string html = """
            <main><div><div><a href="/en/grey-knights"><div><img/><div class="text-xl absolute">Grey Knights</div></div></a>
            <a href="/en/orks"><div><div class="text-xl">Orks</div></div></a></div></div></main>
            """;

        var links = MunitorumParser.ParseFactionLinks(html, new System.Uri("https://mfm.warhammer-community.com/en"));

        Assert.Equal(new[] { "Grey Knights", "Orks" }, links.Select(l => l.Name));
        Assert.Equal("https://mfm.warhammer-community.com/en/orks", links[1].Url);
    }
    }
