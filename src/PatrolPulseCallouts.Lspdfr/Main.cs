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

            // LSPDFR calls Plugin.Initialize() before its own callout manager singleton
            // exists, so an immediate RegisterCallout throws NullReferenceException deep
            // inside LSPDFR (confirmed via RagePluginHook.log: "CalloutManager initialized"
            // is logged AFTER our registration attempt). Retry on a fiber until it succeeds.
            GameFiber.StartNew(RegisterCalloutWhenReady, "PatrolPulseCallouts.Register");
        }

        private static void RegisterCalloutWhenReady()
        {
            while (true)
            {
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
        }

        internal static void Log(string message)
        {
            Game.LogTrivial("[PatrolPulseCallouts] " + message);
        }
    }
}
