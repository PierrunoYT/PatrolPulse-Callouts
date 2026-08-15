# LSPDFR Plugin and Callout Guide

This repository demonstrates an LSPDFR plugin assembly that registers a scripted callout.

## Runtime layers

| Layer | Base type | Responsibility |
|---|---|---|
| Plugin adapter | `LSPD_First_Response.Mod.API.Plugin` | Register callouts when LSPDFR initializes or reloads plugins |
| Callout | `LSPD_First_Response.Mod.Callouts.Callout` | Own one accepted incident, process its stages, and release its resources |
| Core | No game dependency | Hold deterministic discovery progression and outcome weighting |

PatrolPulse uses:

```text
src/PatrolPulseCallouts.Core/
src/PatrolPulseCallouts.Lspdfr/
tests/PatrolPulseCallouts.Core.SmokeTests/
```

## Plugin lifecycle

LSPDFR loads assemblies from `Plugins/LSPDFR` and discovers an exported `Plugin` subclass:

```csharp
public sealed class Main : Plugin
{
    public override void Initialize()
    {
        Functions.RegisterCallout(typeof(AbandonedPoliceCruiser));
    }

    public override void InitializeAgain()
    {
        Functions.RegisterCallout(typeof(AbandonedPoliceCruiser));
    }

    public override void Finally()
    {
    }
}
```

Do not replace this contract with a static RPH entry point or an assembly-level `Rage.Attributes.Plugin` attribute.

## Callout lifecycle

```text
OnBeforeCalloutDisplayed
    -> OnCalloutAccepted or OnCalloutNotAccepted
    -> Process on every callout tick
    -> End
```

- `OnBeforeCalloutDisplayed` chooses a valid location, sets dispatch text, and may create LSPDFR's pre-acceptance area blip. It must not spawn the accepted scene.
- `OnCalloutAccepted` creates the scene and returns `false` if setup cannot complete.
- `Process` advances objectives and detects completion.
- `OnCalloutNotAccepted` releases pre-acceptance resources.
- `End` must be safe after partial setup and from every scenario state.
- Call the applicable base methods so LSPDFR updates its internal acceptance state.

## Approximate search areas

Use the managed callout helpers:

```csharp
CalloutPosition = approximatePosition;
ShowCalloutAreaBlipBeforeAccepting(approximatePosition, searchRadius);
AddMinimumDistanceCheck(minimumDistance, scenePosition);
AddMaximumDistanceCheck(maximumDistance, scenePosition);
```

After acceptance, a radius blip can preserve uncertainty:

```csharp
var searchBlip = new Blip(approximatePosition, searchRadius);
searchBlip.EnableRoute(Color.Yellow);
```

Delete it only when the player discovers the scene.

## Entities and fibers

RPH game and native APIs must run on a `GameFiber`. LSPDFR already drives `Callout.Process`; do not start a second per-tick fiber for callout state.

After any yield, check retained entities again:

```csharp
if (ped != null && ped.Exists())
{
    // safe for this tick
}
```

Track every spawned `Ped`, `Vehicle`, and `Blip` immediately. Delete or dismiss plugin-owned entities in `End`. Units returned by `Functions.RequestBackup` are owned by LSPDFR and must not be manually deleted.

## Pursuits

Use LSPDFR pursuit handles:

```csharp
LHandle pursuit = Functions.CreatePursuit();
Functions.AddPedToPursuit(pursuit, suspect);
Functions.SetPursuitIsActiveForPlayer(pursuit, true);
```

Monitor with `Functions.IsPursuitStillRunning`. If the callout ends while the pursuit remains active, call `Functions.ForceEndPursuit`.

Build 9695 also exposes:

```csharp
Functions.IsPedVisualLost(suspect);
Functions.IsPedVisualLostLonger(suspect);
Functions.GetPedTimeUntilEscape(suspect);
```

## Backup and EMS

Request LSPDFR-owned units with:

```csharp
Functions.RequestBackup(
    position,
    EBackupResponseType.Code3,
    EBackupUnitType.Ambulance,
    string.Empty,
    false,
    false);
```

Medical response must be gated on scene safety.

## Local API references

The checked-in references target LSPDFR Build 9695 and the accompanying RPH SDK:

```text
lspdfr_049_9695_dev/LSPD First Response.XML
lspdfr_049_9695_dev/RagePluginHookSDK.xml
lspdfr_049_9695_dev/RagePluginHookSDK.dll
```

Read these before adding an API call. Prefer documented managed APIs; use `NativeFunction.Natives` only when no managed equivalent exists.

## Build and test

```powershell
dotnet restore PatrolPulseCallouts.slnx --source https://api.nuget.org/v3/index.json -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
dotnet build PatrolPulseCallouts.slnx --configuration Release --no-restore -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
dotnet run --project tests/PatrolPulseCallouts.Core.SmokeTests/PatrolPulseCallouts.Core.SmokeTests.csproj --configuration Release --no-build
```

Compilation and core tests do not prove in-game loading. Restart LSPDFR after deploying, require the explicit PatrolPulse initialization log entry, then exercise the changed callout path.
