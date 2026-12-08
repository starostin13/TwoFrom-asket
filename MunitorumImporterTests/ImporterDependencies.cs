namespace ArmyGeneratorMaui;

internal sealed class Faction;
internal sealed record MunitorumFactionLink(string Name, string Url);

internal static class MunitorumParser
{
    internal static List<MunitorumFactionLink> ParseFactionLinks(string html, Uri baseUri) => throw new NotSupportedException();
    internal static string ParseFactionJson(string html) => throw new NotSupportedException();
}

internal static class JsonFactionReader
{
    internal static Faction Read(string name, string json) => throw new NotSupportedException();
}
