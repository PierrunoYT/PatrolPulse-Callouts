using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PatrolPulseCallouts.Core;

namespace PatrolPulseCallouts.Lspdfr
{
    internal sealed class Configuration
    {
        /// <summary>
        /// Space-separated LSPDFR scanner audio names. Each name must match a <c>.wav</c> under
        /// <c>lspdfr/audio</c> with any trailing <c>_01</c> variant suffix removed, or be a
        /// placeholder such as <c>IN_OR_ON_POSITION</c>. LSPDFR indexes that folder recursively,
        /// so custom recordings dropped into it can be named here as well.
        /// </summary>
        public const string DefaultDispatchScannerAudio =
            "ATTENTION_ALL_UNITS CRIME_OFFICER_IN_NEED_OF_ASSISTANCE IN_OR_ON_POSITION UNITS_RESPOND_CODE_02";

        public float SearchRadius { get; private set; } = 110f;
        public float MinimumCalloutDistance { get; private set; } = 250f;
        public float MaximumCalloutDistance { get; private set; } = 1600f;
        public string DispatchScannerAudio { get; private set; } = DefaultDispatchScannerAudio;

        /// <summary>
        /// Percentage chance that paramedics revive the downed officer. 0 makes the outcome always
        /// fatal, 100 always survivable.
        /// </summary>
        public int OfficerSurvivalChance { get; private set; } = 50;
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
                configuration.DispatchScannerAudio = ReadString(values, "DispatchScannerAudio", DefaultDispatchScannerAudio);
                configuration.OfficerSurvivalChance = ReadInt(values, "OfficerSurvivalChance", 50, 0, 100);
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

        private static string ReadString(IDictionary<string, string> values, string key, string fallback)
        {
            string raw;
            if (!values.TryGetValue(key, out raw) || raw.Length == 0)
            {
                return fallback;
            }
            return raw;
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
