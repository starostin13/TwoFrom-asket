using System.Text;

namespace ArmyGeneratorMaui
{
    internal static class MunitorumImporter
    {
        private static readonly Uri IndexUri = new("https://mfm.warhammer-community.com/en");

        internal static async Task<(int Imported, List<string> Failed)> ImportAllAsync(Func<Faction, Task> onFaction, IProgress<string> progress, CancellationToken cancellationToken = default)
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; ArmyGenerator)");

            progress?.Report("Loading faction list...");
            var links = MunitorumParser.ParseFactionLinks(await GetHtmlAsync(client, IndexUri, cancellationToken), IndexUri);
            if (links.Count == 0)
                throw new InvalidDataException("No factions found on the Munitorum Field Manual page.");

            var imported = 0;
            var failed = new List<string>();
            foreach (var link in links)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report($"Importing {link.Name} ({imported + failed.Count + 1}/{links.Count})...");
                try
                {
                    var html = await GetHtmlAsync(client, new Uri(link.Url), cancellationToken);
                    var faction = JsonFactionReader.Read(link.Name + ".json", MunitorumParser.ParseFactionJson(html));
                    await onFaction(faction);
                    imported++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    failed.Add(link.Name);
                }
            }

            return (imported, failed);
        }

        private static async Task<string> GetHtmlAsync(HttpClient client, Uri uri, CancellationToken cancellationToken)
        {
            var bytes = await client.GetByteArrayAsync(uri, cancellationToken);
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
