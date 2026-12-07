using System.Text;

namespace ArmyGeneratorMaui.Export
{
    internal static class RosterExporter
    {
        public static string ToText(global::Roster roster)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Roster ({roster.Price:N0} Points)");
            sb.AppendLine();
            var faction = Core.MainFaction?.FactionName;
            if (!string.IsNullOrWhiteSpace(faction))
                sb.AppendLine(faction);
            if (!string.IsNullOrWhiteSpace(roster.Detachments))
                sb.AppendLine(roster.Detachments);
            sb.AppendLine($"Strike Force ({roster.MaxSize:N0} Points)");
            sb.AppendLine();

            var attached = roster.ArmyList.Where(u => u.MainUnit is not null).ToList();
            var others = roster.ArmyList.Where(u => u.MainUnit is null).ToList();

            if (attached.Count > 0)
            {
                sb.AppendLine("ATTACHED UNITS");
                sb.AppendLine();
                for (var i = 0; i < attached.Count; i++)
                {
                    var exemplar = attached[i];
                    sb.AppendLine($"Attached unit {i + 1}");
                    sb.AppendLine();
                    sb.AppendLine($"{exemplar.MainUnit.Name} ({exemplar.MainUnit.Price} Points)");
                    sb.AppendLine("• Attached as: Leader (Character)");
                    if (!string.IsNullOrWhiteSpace(exemplar.Enchasment))
                        sb.AppendLine($"• Enhancements: {exemplar.Enchasment}");
                    sb.AppendLine();
                    sb.AppendLine($"{exemplar.AttachedSquad.Name} ({exemplar.AttachedSquad.Price} Points)");
                    sb.AppendLine("• Attached as: Bodyguard");
                    sb.AppendLine();
                }
            }

            if (others.Count > 0)
            {
                sb.AppendLine("OTHER DATASHEETS");
                sb.AppendLine();
                foreach (var exemplar in others)
                {
                    sb.AppendLine($"{exemplar.Name} ({exemplar.Price} Points)");
                    if (!string.IsNullOrWhiteSpace(exemplar.Enchasment))
                        sb.AppendLine($"• Enhancements: {exemplar.Enchasment}");
                    sb.AppendLine();
                }
            }

            return sb.ToString().TrimEnd();
        }
    }
}
