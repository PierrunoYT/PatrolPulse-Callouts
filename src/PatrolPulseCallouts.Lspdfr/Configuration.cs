using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PatrolPulseCallouts.Core;

namespace PatrolPulseCallouts.Lspdfr
{
    internal sealed class Configuration
    {
        public float SearchRadius { get; private set; } = 110f;
        public float MinimumCalloutDistance { get; private set; } = 250f;
        public float MaximumCalloutDistance { get; private set; } = 1600f;
        public ScenarioWeights ScenarioWeights { get; private set; } = new ScenarioWeights();

        public static Configuration Load(string path, out bool loaded)
        {
            var configuration = new Configuration();
            loaded = false;
            try
            {
                if (!File.Exists(path))
                {
                    return configuration;
                }

                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var rawLine in File.ReadAllLines(path))
                {
                    var line = rawLine.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[')
                    {
                        continue;
                    }

                    var separator = line.IndexOf('=');
                    if (separator > 0)
                    {
                        values[line.Substring(0, separator).Trim()] = line.Substring(separator + 1).Trim();
                    }
                }

                configuration.SearchRadius = ReadFloat(values, "SearchRadius", 110f, 70f, 180f);
                configuration.MinimumCalloutDistance = ReadFloat(values, "MinimumCalloutDistance", 250f, 100f, 600f);
                configuration.MaximumCalloutDistance = ReadFloat(values, "MaximumCalloutDistance", 1600f, 800f, 3000f);
                var weights = new ScenarioWeights
                {
                    FootPursuit = ReadInt(values, "FootPursuitWeight", 22, 1, 100),
                    OfficerInjured = ReadInt(values, "OfficerInjuredWeight", 22, 1, 100),
                    OfficerAbducted = ReadInt(values, "OfficerAbductedWeight", 18, 1, 100),
                    Ambush = ReadInt(values, "AmbushWeight", 5, 1, 100),
                    OfficerNeedsAssistance = ReadInt(values, "OfficerNeedsAssistanceWeight", 18, 1, 100),
                    FalseAlarm = ReadInt(values, "FalseAlarmWeight", 15, 1, 100)
                };

                // Keep the valid settings when only the weights are unusable, rather than
                // discarding the whole file over one bad value.
                try
                {
                    weights.Validate();
                    configuration.ScenarioWeights = weights;
                }
                catch (InvalidOperationException exception)
                {
                    Main.Log("Scenario weights rejected, using defaults: " + exception.Message);
                }

                loaded = true;
            }
            catch
            {
                configuration = new Configuration();
                loaded = false;
            }

            return configuration;
        }

        private static int ReadInt(IDictionary<string, string> values, string key, int fallback, int minimum, int maximum)
        {
            string raw;
            int parsed;
            if (!values.TryGetValue(key, out raw) || !int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return fallback;
            }
            return Math.Max(minimum, Math.Min(maximum, parsed));
        }

        private static float ReadFloat(IDictionary<string, string> values, string key, float fallback, float minimum, float maximum)
        {
            string raw;
            float parsed;
            if (!values.TryGetValue(key, out raw) || !float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return fallback;
            }
            return Math.Max(minimum, Math.Min(maximum, parsed));
        }
    }

    internal static class PluginRuntime
    {
        internal static Configuration Configuration { get; set; } = new Configuration();
    }
}
