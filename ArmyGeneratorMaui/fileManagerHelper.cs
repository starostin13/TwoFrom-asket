namespace ArmyGeneratorMaui
{
    internal class FileManagerHelper
    {
        internal static async Task<Faction> GetFactionFromPdfAsync()
        {
            var result = await FilePicker.Default.PickAsync();
            if (result == null)
                return null;

            var extension = Path.GetExtension(result.FileName);
            if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                using var stream = await result.OpenReadAsync();
                using var reader = new StreamReader(stream);
                return JsonFactionReader.Read(result.FileName, await reader.ReadToEndAsync());
            }
            if (extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                return new Faction(result.FullPath, DataResourceType.PDF);
            if (extension.Equals(".cat", StringComparison.OrdinalIgnoreCase))
                return new Faction(result.FullPath, DataResourceType.CAT);

            throw new InvalidDataException("Supported file types: JSON, PDF and CAT.");
        }
    }
}