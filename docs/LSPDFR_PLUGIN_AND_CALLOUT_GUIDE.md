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

LSPDFR loads assemblies from `Plugins/LSPDFR` and discovers an exported `Plugin` subclass.

Do not replace this contract with a static RPH entry point or an assembly-level `Rage.Attributes.Plugin` attribute.

### Registration timing

Registering directly inside `Initialize()` or `InitializeAgain()` throws. On Build 9695, LSPDFR calls plugin initialization from *inside* its `CalloutManager` constructor, before the manager singleton field has been assigned, so `Functions.RegisterCallout` dereferences null:

```text
Error while initializing plugin: <Plugin>: Object reference not set to an instance of an object.
   at LSPD_First_Response.Mod.API.Functions.RegisterCallout(Type type)
   at <Plugin>.Start()
   at XFRBDVEOmUFRXKTvrEIAdUBcTHLNc.rpTTiSIsGkkFXgwCEnWYkOKlIiYR() in ...\Mod\Callouts\CalloutManager.cs
```

Register from a `GameFiber` that retries until the constructor has completed:

```csharp
var generation = ++registrationGeneration;
GameFiber.StartNew(() => RegisterCalloutWhenReady(generation), "Register");
```

Two further constraints follow from that constructor:

- It rebuilds its callout list from LSPDFR's own assembly, discarding external registrations, so every initialization call must register again. Registering only once loses the callout after a reload.
- `Functions.RegisterCallout` is an unguarded list append with no de-duplication, so a callout registered twice is selected twice as often. Because initialization can be re-entered while a retry is still pending, supersede pending attempts (the generation counter above) rather than allowing both to complete.

Bound the retry loop and log the failure instead of retrying forever.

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

Track every spawned `Ped`, `Vehicle`, `Object`, and `Blip` immediately. Units returned by `Functions.RequestBackup` are owned by LSPDFR and must not be manually deleted.

### Releasing entities

`Delete()` removes an entity instantly, in full view of the player. At the end of a successful callout the player is standing in the scene, so deleting the officer they just rescued makes them vanish. Prefer `Dismiss()` for entities that survive, and reserve `Delete()` for declines, timeouts, setup failures, and other aborts:

```csharp
if (completedSuccessfully && entity.IsAlive)
{
    entity.Dismiss();   // hand back to the game; it despawns naturally offscreen
}
else
{
    entity.Delete();
}
```

## Spawn positions

`Vector3.Around` also displaces the Z axis, so it can place a ped inside geometry, underground, or in mid-air. Only `Around2D` preserves the source Z. Take the offset in 2D, then resolve it onto ground a ped can stand on:

```csharp
var candidate = center.Around2D(minimumDistance, maximumDistance);

Vector3 safePosition;
if (NativeFunction.Natives.GET_SAFE_COORD_FOR_PED<bool>(
        candidate.X, candidate.Y, center.Z, true, out safePosition, 16))
{
    return safePosition;
}

var groundZ = World.GetGroundZ(new Vector3(candidate.X, candidate.Y, center.Z + 25f), false, false);
```

Flag `16` selects flat ground; `0` is documented as crash-prone. Use `GET_CLOSEST_VEHICLE_NODE_WITH_HEADING` instead when the position is for a vehicle.

## Per-tick tasks and prompts

`Process` runs every tick, so anything issued there repeats every tick:

- Re-issuing a ped task (`TASK_LEAVE_VEHICLE`, movement tasks) restarts its animation each frame, and the ped never finishes it. Guard task issuance with a flag.
- `Game.DisplayHelp` restarts the help box each frame. Throttle repeats to a few seconds.
- Prefer `TASK_FOLLOW_NAV_MESH_TO_COORD` over `TASK_GO_STRAIGHT_TO_COORD`; the latter ignores pathfinding and walks peds into walls.

`Game.IsKeyDown` is edge-triggered (true once per press) and is the correct choice for prompts; `Game.IsKeyDownRightNow` reports the continuous key state.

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

## Scanner audio

`Functions.PlayScannerAudioUsingPosition` takes a space-separated list of audio names. An unknown name plays nothing; the rest of the line still plays, so a partly wrong line sounds like a truncated transmission rather than an obvious failure. Each bad name is reported in `RagePluginHook.log` as:

```text
LSPD First Response: PlayAction: Failed to find OFFICER_NEEDS_ASSISTANCE
```

Note the message contains neither "scanner" nor "audio", so searching the log for those words will not surface it — grep for `PlayAction: Failed to find`.

LSPDFR indexes `<GTA V>/lspdfr/audio` recursively for `*.wav`. A name is the file name with any trailing variant suffix removed, so `UNITS_RESPOND_CODE_02_01.wav` and `UNITS_RESPOND_CODE_02_02.wav` are both reached by `UNITS_RESPOND_CODE_02`, and LSPDFR picks one at random. A file with no suffix is referenced by its plain name.

Verify names against the installed audio folder rather than guessing; several plausible-looking names do not exist, and both of these shipped in this repository:

| Invalid | Actual |
|---|---|
| `OFFICER_NEEDS_ASSISTANCE` | `CRIME_OFFICER_IN_NEED_OF_ASSISTANCE` |
| `UNITS_RESPOND_CODE_2` | `UNITS_RESPOND_CODE_02` |

`IN_OR_ON_POSITION` is a placeholder, not a file; LSPDFR substitutes the street or area name for the position argument.

### The position must be on a road

`PlayScannerAudioUsingPosition` guards its whole body on `IS_POINT_ON_ROAD(x, y, z, 0)` (`0x125BF4ABFC536B09`). If the position fails that test, **nothing plays at all** — not even the dispatch intro — and nothing is logged. Correct audio names are not sufficient.

An approximate or randomised position is rarely on a road, so resolve one before calling:

```csharp
Vector3 nearestRoad;
if (TryFindStreetPosition(approximatePosition, out nearestRoad) && IsOnRoad(nearestRoad))
{
    dispatchPosition = nearestRoad;
}
```

A position from `GET_CLOSEST_VEHICLE_NODE_WITH_HEADING` satisfies the test; an offset taken with `Around`/`Around2D` generally does not. Distinguishing this failure from a bad audio name is only possible by elimination: a bad name logs `PlayAction: Failed to find`, an off-road position logs nothing.

### Custom audio

Because the folder is indexed recursively, custom lines need no registration — place a `.wav` anywhere under `lspdfr/audio` and reference it by name:

```text
<GTA V>/lspdfr/audio/scanner/PatrolPulse/PATROLPULSE_ABANDONED_CRUISER_01.wav
```

```ini
DispatchScannerAudio=ATTENTION_ALL_UNITS PATROLPULSE_ABANDONED_CRUISER IN_OR_ON_POSITION UNITS_RESPOND_CODE_02
```

Match the stock format so a custom clip does not stand out mid-sequence: mono, 44.1 kHz, no leading or trailing silence, and the same radio processing and speech cadence as the surrounding stock lines.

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

`RequestBackup` returns the responding `Vehicle`. Hold that reference to detect arrival, but never track, dismiss, or delete it or its occupants — they belong to LSPDFR.

### Medics only attend dead peds

LSPDFR's medic task filters candidates on `Entity.IsDead`. A ped that merely *looks* incapacitated — low health, invincible, playing a slumped or collapsed scenario — is skipped, and the task aborts with:

```text
Aborting MedicInvestigate: There was nothing for the medics to do.
```

An injured ped the player is meant to rescue cannot be dead, so its treatment has to be staged directly: wait for the ambulance to reach the casualty, walk a paramedic over, and start `CODE_HUMAN_MEDIC_TEND_TO_DEAD` on them. Clear the borrowed medic's tasks afterwards to hand them back.

Arrival is also slower than it looks — an ambulance can take 20 seconds or more just to begin its approach. Gate the outcome on the vehicle's distance to the casualty, never on a fixed timer from the request.

## Local API references

These references target LSPDFR Build 9695 and the accompanying RPH SDK. They are not in version control, since they belong to G17 Media and the RPH authors. Obtain the LSPDFR XML from the LSPDFR developer kit and the SDK from ragepluginhook.net, then place them at:

```text
lspdfr_049_9695_dev/LSPD First Response.XML
lspdfr_049_9695_dev/RagePluginHookSDK.xml
lspdfr_049_9695_dev/RagePluginHookSDK.dll
```

Neither is required to build. LSPDFR resolves from `$(GtaVRoot)/Plugins/LSPD First Response.dll` and RAGE Plugin Hook comes from the `RagePluginHook` NuGet package.

Read them before adding an API call. Prefer documented managed APIs; use `NativeFunction.Natives` only when no managed equivalent exists.

Be aware the LSPDFR XML documents signatures only. Every behavioural constraint in this guide — the registration timing, the `IS_POINT_ON_ROAD` guard on scanner audio, medics filtering on `IsDead` — is absent from it and was established by reading the shipped assembly.

## Build and test

```powershell
dotnet restore PatrolPulseCallouts.slnx --source https://api.nuget.org/v3/index.json -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
dotnet build PatrolPulseCallouts.slnx --configuration Release --no-restore -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
dotnet run --project tests/PatrolPulseCallouts.Core.SmokeTests/PatrolPulseCallouts.Core.SmokeTests.csproj --configuration Release --no-build
```

Compilation and core tests do not prove in-game loading. Restart LSPDFR after deploying, require the explicit PatrolPulse initialization log entry, then exercise the changed callout path.
