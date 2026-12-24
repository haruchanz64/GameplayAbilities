using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;

namespace GameplayAbilities.Editor.Export
{
    /// <summary>
    /// Exports AbilitySystemRunner event history and current state snapshot to JSON or CSV.
    /// </summary>
    public static class AbilityTraceExporter
    {
        public static string BuildJson(AbilitySystemRunner runner)
        {
            if (runner == null)
            {
                return "{}";
            }

            StringBuilder sb = new(1024);
            sb.AppendLine("{");
            sb.Append("  \"owner\": \"").Append(EscapeJson(runner.OwnerName)).AppendLine("\",");
            sb.Append("  \"simulationTick\": ").Append(runner.SimulationTick).AppendLine(",");
            sb.Append("  \"stateHash\": \"").Append(runner.ComputeStateHash().ToString("X16")).AppendLine("\",");

            // Attributes
            sb.AppendLine("  \"attributes\": [");
            IReadOnlyList<string> ids = runner.Attributes.OrderedIds;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                float b = runner.Attributes.GetBaseValue(id);
                float c = runner.Attributes.GetCurrentValue(id);
                sb.Append("    { \"id\": \"").Append(EscapeJson(id))
                    .Append("\", \"base\": ").Append(b.ToString("0.####", CultureInfo.InvariantCulture))
                    .Append(", \"current\": ").Append(c.ToString("0.####", CultureInfo.InvariantCulture))
                    .Append(i < ids.Count - 1 ? " }," : " }")
                    .AppendLine();
            }
            sb.AppendLine("  ],");

            // Active tags
            sb.AppendLine("  \"tags\": [");
            List<ActiveTagDebugEntry> tags = runner.Tags.CaptureDebugEntries();
            for (int i = 0; i < tags.Count; i++)
            {
                sb.Append("    { \"path\": \"").Append(EscapeJson(tags[i].Tag.Path))
                    .Append("\", \"exactCount\": ").Append(tags[i].ExactCount)
                    .Append(", \"hierarchyCount\": ").Append(tags[i].HierarchyCount)
                    .Append(i < tags.Count - 1 ? " }," : " }")
                    .AppendLine();
            }
            sb.AppendLine("  ],");

            // Events
            sb.AppendLine("  \"events\": [");
            IReadOnlyList<AbilitySystemEventRecord> events = runner.EventHistory;
            for (int i = 0; i < events.Count; i++)
            {
                AbilitySystemEventRecord ev = events[i];
                sb.Append("    { \"tick\": ").Append(ev.SimulationTick)
                    .Append(", \"type\": \"").Append(ev.EventType)
                    .Append("\", \"summary\": \"").Append(EscapeJson(ev.Summary))
                    .Append("\", \"predictionKey\": \"").Append(EscapeJson(ev.PredictionKey.ToString()))
                    .Append("\", \"stateHash\": \"").Append(ev.StateHash.ToString("X16")).Append("\"")
                    .Append(i < events.Count - 1 ? " }," : " }")
                    .AppendLine();
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        public static string BuildCsv(AbilitySystemRunner runner)
        {
            StringBuilder sb = new(512);
            sb.AppendLine("tick,event_type,prediction_key,state_hash,summary");

            if (runner != null)
            {
                IReadOnlyList<AbilitySystemEventRecord> events = runner.EventHistory;
                for (int i = 0; i < events.Count; i++)
                {
                    AbilitySystemEventRecord ev = events[i];
                    sb.Append(ev.SimulationTick).Append(',')
                        .Append(ev.EventType).Append(',')
                        .Append(EscapeCsv(ev.PredictionKey.ToString())).Append(',')
                        .Append(ev.StateHash.ToString("X16")).Append(',')
                        .Append(EscapeCsv(ev.Summary))
                        .AppendLine();
                }
            }

            return sb.ToString();
        }

        public static void WriteJson(AbilitySystemRunner runner, string filePath)
        {
            File.WriteAllText(filePath, BuildJson(runner), Encoding.UTF8);
        }

        public static void WriteCsv(AbilitySystemRunner runner, string filePath)
        {
            File.WriteAllText(filePath, BuildCsv(runner), Encoding.UTF8);
        }

        private static string EscapeJson(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }
            return raw.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static string EscapeCsv(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }
            if (raw.Contains(",") || raw.Contains("\"") || raw.Contains("\n"))
            {
                return $"\"{raw.Replace("\"", "\"\"")}\"";
            }
            return raw;
        }
    }
}
