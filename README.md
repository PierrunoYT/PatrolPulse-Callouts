# PatrolPulse Callouts

PatrolPulse Callouts is an LSPDFR callout plugin built around investigative incidents rather than exact markers and scripted dialogue queues.

Version 0.1.0 contains one flagship callout: **Abandoned Police Cruiser**.

## Abandoned Police Cruiser

An officer has failed multiple status checks. Dispatch supplies an approximate last-known area, but the officer's status and exact location are unknown.

The player must:

1. search the approximate area;
2. locate the abandoned cruiser;
3. inspect the vehicle;
4. search the surrounding ground for the officer's discarded radio; and
5. respond to the incident that develops.

The selected outcome is never named in player-facing text or routine logs.

### Possible outcomes

- **Foot pursuit:** locate the missing officer and assist with a fleeing suspect.
- **Officer down:** find the officer unresponsive, secure the scene, and request EMS. Whether the paramedics bring them back is decided at the scene.
- **Officer abducted:** follow a BOLO, pursue the suspect vehicle, and rescue the officer.
- **Ambush:** survive an uncommon armed attack and secure the scene.
- **Officer needs assistance:** locate an active confrontation and assist the officer.
- **False alarm:** locate the officer and establish that equipment failure caused the missed checks.

Ambush is deliberately weighted below every other outcome. False alarm remains selectable so approaching the scene never guarantees violence.

## Requirements

- Grand Theft Auto V
- RAGE Plugin Hook
- LSPDFR
- .NET Framework 4.8 runtime

## Installation

Copy the contents of `dist` into the GTA V installation directory. Confirm these files exist:

```text
<GTA V>/Plugins/LSPDFR/PatrolPulseCallouts.dll
<GTA V>/Plugins/LSPDFR/PatrolPulseCallouts.Core.dll
<GTA V>/Plugins/LSPDFR/PatrolPulseCallouts.ini
```

Start GTA V through RAGE Plugin Hook, initialize LSPDFR, and go on duty. Do not use RPH's `LoadPlugin` command: this is an LSPDFR plugin loaded from `Plugins/LSPDFR`.

Successful initialization writes:

```text
[PatrolPulseCallouts] v0.1.0 initialized by LSPDFR; Abandoned Police Cruiser registered.
```

LSPDFR listing the DLL only proves discovery. Restart LSPDFR or GTA V after replacing either DLL because the active AppDomain retains loaded assemblies.

## Configuration

`Plugins/LSPDFR/PatrolPulseCallouts.ini` controls search geometry and scenario weighting:

```ini
[Search]
SearchRadius=110
MinimumCalloutDistance=250
MaximumCalloutDistance=1600

[Audio]
DispatchScannerAudio=ATTENTION_ALL_UNITS CRIME_OFFICER_IN_NEED_OF_ASSISTANCE IN_OR_ON_POSITION UNITS_RESPOND_CODE_02

[Outcomes]
OfficerSurvivalChance=50

[ScenarioWeights]
FootPursuitWeight=22
OfficerInjuredWeight=22
OfficerAbductedWeight=18
AmbushWeight=5
OfficerNeedsAssistanceWeight=18
FalseAlarmWeight=15
```

Every weight must remain positive. `AmbushWeight` must remain less than half of every non-ambush weight. An invalid weight block falls back to the default weights and logs the reason; the search settings in the same file are still applied.

### Custom dispatch audio

`DispatchScannerAudio` is a space-separated list of LSPDFR scanner audio names. Each name is a `.wav` under `<GTA V>/lspdfr/audio` with any trailing `_01` variant suffix removed; `IN_OR_ON_POSITION` is a placeholder LSPDFR replaces with the street or area name.

LSPDFR indexes that folder recursively, so your own recording works with no registration step — drop it in and name it:

```text
<GTA V>/lspdfr/audio/scanner/PatrolPulse/PATROLPULSE_ABANDONED_CRUISER_01.wav
```

```ini
DispatchScannerAudio=ATTENTION_ALL_UNITS PATROLPULSE_ABANDONED_CRUISER IN_OR_ON_POSITION UNITS_RESPOND_CODE_02
```

Use mono 44.1 kHz with no leading or trailing silence so the clip sits naturally between the stock lines. An unrecognised name plays silently and is not logged, so check spelling against the audio folder.

## Building

The installed LSPDFR assembly must exist at `<GtaVRoot>/Plugins/LSPD First Response.dll`.

```powershell
dotnet restore PatrolPulseCallouts.slnx --source https://api.nuget.org/v3/index.json -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
dotnet build PatrolPulseCallouts.slnx --configuration Release --no-restore -p:GtaVRoot="D:/SteamLibrary/steamapps/common/Grand Theft Auto V Enhanced"
```

Run deterministic core behavior checks:

```powershell
dotnet run --project tests/PatrolPulseCallouts.Core.SmokeTests/PatrolPulseCallouts.Core.SmokeTests.csproj --configuration Release --no-build
```

## Project layout

```text
src/PatrolPulseCallouts.Core/
    CalloutStateMachine.cs             Ordered discovery flow and weighted outcome selection
src/PatrolPulseCallouts.Lspdfr/
    Main.cs                            LSPDFR plugin lifecycle and registration
    Configuration.cs                   INI parsing and validated defaults
    Callouts/AbandonedPoliceCruiser.cs World entities, investigation, six outcomes, cleanup
tests/PatrolPulseCallouts.Core.SmokeTests/
dist/Plugins/LSPDFR/                   Installable release artifacts
dist/release/                          Versioned release folders and zips
lspdfr_049_9695_dev/                   Local LSPDFR and RPH API references (not in version control)
```

## License

MIT. See [LICENSE](LICENSE).

This covers PatrolPulse Callouts itself. LSPDFR, RAGE Plugin Hook, and the scanner audio the dispatch call plays belong to their respective authors and are not redistributed here.

## Verification boundary

The release build and smoke scenarios verify compilation, discovery ordering, outcome reachability, and ambush-weight invariants. Actual loading, scene behavior, pursuits, input handling, and entity cleanup require an in-game run after restarting LSPDFR.
