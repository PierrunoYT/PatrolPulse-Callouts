# PatrolPulse Callouts Repository Guidance

## Product Direction

PatrolPulse Callouts is an **LSPDFR callout plugin**. Everything it does happens inside an accepted callout. Do not add background world monitoring, automatic incident detection, or any always-on system that runs outside the callout lifecycle.

The v0.1 flagship callout is **Abandoned Police Cruiser**. Build this callout deeply before adding another callout.

Dispatch premise:

- An officer has failed multiple status checks.
- Dispatch provides an approximate last-known area, not an exact incident marker.
- The player must find an abandoned police cruiser, inspect the surroundings, discover clues, and determine what happened.
- Do not reveal the selected outcome in notifications, subtitles, help text, scanner audio, or routine log messages.

Supported outcomes:

1. Foot pursuit: the officer left the cruiser chasing a suspect; discovery may lead to an arrest, fight, or pursuit.
2. Officer down: the player locates the officer unresponsive, secures the scene, and requests EMS; a suspect may remain nearby. Whether the paramedics revive the officer is decided at the scene. The officer must be genuinely dead rather than a living ped posed as a casualty — LSPDFR's medics filter on `IsDead` and ignore anything else, and a living ped stands up and walks off the moment the callout releases it. A revived officer must be given somewhere to go, such as the ambulance, before the callout releases him, for the same reason.
3. Officer abducted: evidence or a witness supplies a vehicle description, dispatch issues a BOLO, and locating the vehicle may lead to a stop, pursuit, and rescue.
4. Ambush: armed suspects attack during the investigation. This outcome must be substantially less frequent than the others.
5. Officer needs assistance: shouting or gunfire leads the player to an officer confronting multiple suspects away from the cruiser.
6. False alarm: the officer returns with a believable nonviolent explanation such as radio failure.

Avoid a linear marker-dialogue-attack sequence. The required progression is:

```text
Missing officer
    -> approximate last-known area
    -> search
    -> cruiser discovery
    -> scene inspection
    -> clue discovery
    -> hidden scenario development
    -> resolution
```

## Runtime Contract

PatrolPulse Callouts is loaded by **LSPDFR**, not as a standalone RAGE Plugin Hook plugin.

The loadable adapter entry point must be an exported class named `PatrolPulseCallouts.Lspdfr.Main` that inherits `LSPD_First_Response.Mod.API.Plugin` and overrides:

- `Initialize()` to register callouts;
- `InitializeAgain()` to restore registration safely after LSPDFR reloads plugins; and
- `Finally()` to detach handlers and clean up plugin-owned runtime resources.

Do not use a static RPH `Main()` entry point or an assembly-level `Rage.Attributes.Plugin` entry point. Do not instruct users to run RPH's `LoadPlugin` command.

Register the flagship with:

```csharp
Functions.RegisterCallout(typeof(AbandonedPoliceCruiser));
```

Do not call it directly from `Initialize()` or `InitializeAgain()`. LSPDFR invokes plugin initialization from inside its own `CalloutManager` constructor, before the manager singleton is assigned, so a direct call throws `NullReferenceException` inside LSPDFR and the callout is never registered. Register from a retrying `GameFiber`, re-register on every initialization call (the constructor discards external registrations), and supersede any pending attempt so the callout cannot be registered twice — `RegisterCallout` is an unguarded list append and a duplicate doubles the selection weight. See `docs/LSPDFR_PLUGIN_AND_CALLOUT_GUIDE.md`.

`AbandonedPoliceCruiser` must inherit `LSPD_First_Response.Mod.Callouts.Callout` and implement the documented lifecycle:

```text
OnBeforeCalloutDisplayed
    -> OnCalloutAccepted or OnCalloutNotAccepted
    -> Process
    -> End
```

Call the applicable base lifecycle methods. `End()` must remain safe when invoked from any scenario state or after partial setup.

## Architecture

Keep branching, weighting, discovery transitions, and completion rules independent of game APIs:

```text
src/PatrolPulseCallouts.Core/       netstandard2.0; deterministic callout state and decisions
src/PatrolPulseCallouts.Lspdfr/     net48; LSPDFR/RPH adapter, entities, tasks, pursuits, UI
tests/PatrolPulseCallouts.Core.SmokeTests/
```

Game-facing code translates world observations into core state transitions and applies resulting commands. `PatrolPulseCallouts.Core` must not reference `Rage` or `LSPD_First_Response`.

Use `GameFiber` for game-world work; never use raw threads. Any loop must yield or sleep. After a fiber yields, revalidate every retained game entity before accessing it.

The callout owns every entity and blip it spawns. Track them immediately and release them in `End()`. Observe but do not manually delete units owned by `Functions.RequestBackup`.

## API Documentation

The API references targeting LSPDFR Build 9695 and the accompanying RPH SDK live outside version control, because they are not ours to redistribute. Place them at:

```text
lspdfr_049_9695_dev/LSPD First Response.XML
lspdfr_049_9695_dev/RagePluginHookSDK.xml
lspdfr_049_9695_dev/RagePluginHookSDK.dll
```

The LSPDFR XML comes from the LSPDFR developer kit and the RPH SDK from ragepluginhook.net. Neither is needed to build: LSPDFR resolves from `$(GtaVRoot)/Plugins` and RAGE Plugin Hook comes from NuGet. The XML is also thin — it documents signatures but none of the behaviour recorded in the guide below, which was established by reading the shipped assemblies.

The repository guide is:

```text
docs/LSPDFR_PLUGIN_AND_CALLOUT_GUIDE.md
```

Read the local XML documentation before introducing an LSPDFR or RPH API call. Prefer documented managed APIs over native calls. Use natives only when the required behavior is not exposed by the managed SDK.

## Callout Behavior Invariants

- Select one outcome per accepted callout and keep it stable.
- The player receives only an approximate search area before locating the cruiser.
- Do not spawn the accepted scene from `OnBeforeCalloutDisplayed`; world creation begins in `OnCalloutAccepted`.
- Do not expose exact clue, officer, or suspect locations before the player earns them through discovery.
- Do not encode the outcome name in player-visible text or routine logs.
- Weight the ambush outcome substantially below every non-ambush outcome.
- Every outcome must have a reachable resolution and cancellation path.
- Pursuits must use LSPDFR pursuit handles and must not outlive callout cleanup.
- EMS is requested only after the injured-officer scene is safe.
- False alarm must remain a real selectable outcome.
- Ending or declining the callout must not leak entities, blips, fibers, pursuits, event handlers, or relationship changes.
- An outcome must not resolve while the player is too far away to witness it.
- A search area for a moving target must be refreshed as the target moves. A static area fixed to a first sighting goes stale within seconds against a driving vehicle and makes the objective unfindable.
- An officer the player is meant to rescue must survive long enough to be rescued.

## World Interaction Rules

These are recurring defect sources; violating them produces bugs that compile, pass the smoke tests, and only appear in game.

- Never position a spawn with `Vector3.Around`; it displaces the Z axis and drops peds into geometry or mid-air. Offset with `Around2D` and resolve onto walkable ground (`GET_SAFE_COORD_FOR_PED`, flag `16`, falling back to `World.GetGroundZ`). Use `GET_CLOSEST_VEHICLE_NODE_WITH_HEADING` for vehicles.
- Do not ground-place a prop the player is far from. `PLACE_OBJECT_ON_GROUND_PROPERLY` and `World.GetGroundZ` need streamed collision, and the accepted scene is created hundreds of metres away, so a prop placed then hangs in mid-air. Create it once the player reaches the scene, then freeze it so physics cannot roll it away from its blip.
- Release surviving entities with `Dismiss()` on a successful resolution; the player is standing in the scene and `Delete()` makes them pop out of existence. `Delete()` stays correct for declines, timeouts, and setup failures.
- Do not let a resolution and its cleanup land on the same tick as dialogue or a notification the player still needs to read.
- `Process` runs every tick. Guard ped tasks behind a flag so they are issued once, and throttle `Game.DisplayHelp`; re-issuing either every frame restarts it perpetually.
- Walk peds with `TASK_FOLLOW_NAV_MESH_TO_COORD`, not `TASK_GO_STRAIGHT_TO_COORD`.
- `PlayScannerAudioUsingPosition` plays nothing, and logs nothing, unless the position passes `IS_POINT_ON_ROAD`. Always pass a road position (a vehicle node), never a randomised or offset one.
- Verify every scanner audio name against `<GTA V>/lspdfr/audio` before using it. Names drop the trailing `_01` variant suffix. An unknown name is skipped while the rest of the line still plays; it is reported as `PlayAction: Failed to find <NAME>`, which contains neither "scanner" nor "audio" and so is easy to miss when searching the log.
- Never delete, dismiss, or re-task a ped the player has arrested, cuffed, grabbed, frisked, or stopped. LSPDFR owns that ped for its transport flow, and removing it aborts the arrest with `Suspect ceased to exist` and strands the player. Check with `Functions.IsPedArrested` and the related `IsPed*` predicates before releasing any ped.
- Do not end a callout on the same tick an outcome resolves. Hold the scene open long enough to read the resolution, and never tear down while a player interaction is in progress.
- Never gate on a fixed timer where the real wait is a unit physically travelling to the scene. Requested backup can take far longer than expected to arrive, and tearing the scene down first deletes the very ped it was dispatched for — LSPDFR then reports `Aborting MedicInvestigate: There was nothing for the medics to do`. Wait on the arriving unit's position, with a generous timeout as the fallback.
- Arm any ped tasked into combat. An unarmed ped charging the player reads as a bug rather than a threat.
- `Game.IsKeyDown` is edge-triggered and is the correct prompt check; `Game.IsKeyDownRightNow` is the continuous state.

## Installation and Loading

Deploy PatrolPulse files to:

```text
<GTA V>/Plugins/LSPDFR/PatrolPulseCallouts.dll
<GTA V>/Plugins/LSPDFR/PatrolPulseCallouts.Core.dll
<GTA V>/Plugins/LSPDFR/PatrolPulseCallouts.ini
```

LSPDFR discovers the plugin when it initializes and the player goes on duty. After replacing a DLL, restart LSPDFR or GTA V through RAGE Plugin Hook because the current LSPDFR AppDomain retains loaded assemblies.

Successful initialization must write an explicit entry such as:

```text
[PatrolPulseCallouts] v<version> initialized by LSPDFR; Abandoned Police Cruiser registered.
```

Assembly discovery alone is not successful initialization.

## Local Enhanced Installation

The detected development installation is:

```text
D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced
```

Its plugin deployment directory is:

```text
D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced/plugins/LSPDFR
```

Build against the installed API with:

```powershell
dotnet build PatrolPulseCallouts.slnx --configuration Release --no-restore -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
```

## Release Packaging

Every new release gets its own versioned folder and zip archive under `dist/release/`, built from `dist/Plugins/LSPDFR`:

```text
dist/release/PatrolPulseCallouts-v<version>/Plugins/LSPDFR/PatrolPulseCallouts.dll
dist/release/PatrolPulseCallouts-v<version>/Plugins/LSPDFR/PatrolPulseCallouts.Core.dll
dist/release/PatrolPulseCallouts-v<version>/Plugins/LSPDFR/PatrolPulseCallouts.ini
dist/release/PatrolPulseCallouts-v<version>/README.md
dist/release/PatrolPulseCallouts-v<version>/CHANGELOG.md
dist/release/PatrolPulseCallouts-v<version>/LICENSE
dist/release/PatrolPulseCallouts-v<version>.zip
```

`README.md`, `CHANGELOG.md`, and `LICENSE` are copied in alongside the payload and are included in the archive, so the download carries its own install instructions and release notes. The licence ships because MIT requires the notice to accompany copies of the software, and the archive is a copy. The zip contains the folder's contents, meaning `Plugins/` sits at the archive root and extracts straight into the GTA V directory.

`<version>` matches the `Version` constant in `src/PatrolPulseCallouts.Lspdfr/Main.cs`. Create the versioned folder and zip whenever that constant changes, and rebuild them whenever the payload or the release notes for an unpublished version change. Once a version has actually been published, treat its folder and zip as immutable and move to a new version instead.

## Verification

For every permanent behavior change:

1. Build the complete release solution with zero errors.
2. Confirm `PatrolPulseCallouts.Lspdfr.Main` inherits `Plugin` and overrides all three lifecycle methods.
3. Run the core smoke scenarios:

   ```powershell
   dotnet run --project tests/PatrolPulseCallouts.Core.SmokeTests/PatrolPulseCallouts.Core.SmokeTests.csproj --configuration Release --no-build
   ```

4. Exercise the changed callout path in game. Verify registration, acceptance, search-area behavior, discovery transitions, scenario resolution, and cleanup as applicable.
5. Copy release artifacts to both `dist/Plugins/LSPDFR` and the local Enhanced installation.
6. Compare hashes between build, distribution, and installed copies.
7. Restart LSPDFR and require the explicit PatrolPulse initialization and callout-registration log entry.
8. If the `Version` constant changed, package the release per **Release Packaging** above.
9. Commit the change. Every change that reaches this point (build clean, smoke tests pass) gets its own commit before moving to the next task — do not batch unrelated changes together or leave verified work uncommitted.

Do not claim in-game loading or behavior from build success, assembly discovery, or unit tests alone.