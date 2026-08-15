using System;
using System.IO;
using LSPD_First_Response.Mod.API;
using PatrolPulseCallouts.Lspdfr.Callouts;
using Rage;

namespace PatrolPulseCallouts.Lspdfr
{
    public sealed class Main : Plugin
    {
        private const string Version = "0.1.0";
        private const int MaximumRegistrationAttempts = 120;

        private static int registrationGeneration;

        public override void Initialize()
        {
            Start();
        }

        public override void InitializeAgain()
        {
            Start();
        }

        public override void Finally()
        {
            PluginRuntime.Configuration = new Configuration();
            Log("stopped.");
        }

        private static void Start()
        {
            var path = Path.GetFullPath(Path.Combine("Plugins", "LSPDFR", "PatrolPulseCallouts.ini"));
            bool loaded;
            PluginRuntime.Configuration = Configuration.Load(path, out loaded);
            Log("Configuration " + (loaded ? "loaded from " : "defaults used for ") + path);

            // LSPDFR invokes this from inside its CalloutManager constructor, before the manager
            // singleton field is assigned, so an immediate RegisterCallout dereferences null and
            // throws inside LSPDFR. Retry on a fiber until the constructor has finished.
            //
            // That constructor also rebuilds the callout list from LSPDFR's own assembly, discarding
            // external registrations, so re-registering on every call is required. The generation
            // counter makes a newer call supersede any still-pending one, so overlapping calls
            // cannot both register and double this callout's selection weight.
            var generation = ++registrationGeneration;
            GameFiber.StartNew(() => RegisterCalloutWhenReady(generation), "PatrolPulseCallouts.Register");
        }

        private static void RegisterCalloutWhenReady(int generation)
        {
            for (var attempt = 0; attempt < MaximumRegistrationAttempts; attempt++)
            {
                if (generation != registrationGeneration)
                {
                    return;
                }

                try
                {
                    Functions.RegisterCallout(typeof(AbandonedPoliceCruiser));
                    Log("v" + Version + " initialized by LSPDFR; Abandoned Police Cruiser registered.");
                    return;
                }
                catch (NullReferenceException)
                {
                    GameFiber.Sleep(250);
                }
            }

            Log("v" + Version + " could not register Abandoned Police Cruiser; LSPDFR's callout manager never became available.");
        }

        internal static void Log(string message)
        {
            Game.LogTrivial("[PatrolPulseCallouts] " + message);
        }
    }
}
