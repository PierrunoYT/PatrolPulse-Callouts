# LCPDFR listing copy — PatrolPulse Callouts v0.1.0

Paste-ready text for the "File Information" step of the upload form.

---

## File Name

```
PatrolPulse Callouts
```

## Short Description

Must be at least 20 characters, shown under the title.

```
An investigative LSPDFR callout. An officer has missed status checks, and dispatch can give you an approximate area and nothing else.
```

## Tags

```
callout, callouts, lspdfr, police, investigation, script, plugin
```

## Compatibility

Pick **LSPDFR 0.4.9** if the dropdown lists specific versions. It is built and tested
against LSPDFR 0.4.9 (build 9695). Only choose "All Versions" if no specific option exists.

## Screenshot

Upload `docs/media/release-card.png` in the attachment area.

---

## About This File

An officer has missed multiple status checks. Dispatch can give you an approximate area
and nothing else — no marker on the incident, and no description of what happened. You
find that out by working the scene.

PatrolPulse Callouts is built around investigation rather than markers and scripted
dialogue queues. Version 0.1.0 contains one deep callout: **Abandoned Police Cruiser**.

**How it plays**

1. Search the approximate last-known area — a radius, not a waypoint.
2. Find the abandoned cruiser: door open, engine running, nobody inside.
3. Inspect the vehicle.
4. Search the ground nearby for the officer's discarded radio.
5. One of six incidents develops around you.

The outcome is chosen once per callout and is never named in dispatch, subtitles, help
text, scanner audio, or logs. Two scenes that look identical can end completely
differently.

**The six outcomes**

- **Foot pursuit** — the officer left the car chasing someone.
- **Officer down** — secure the scene and call EMS. Whether the paramedics bring them
  back is decided at the scene, not before.
- **Abducted** — a BOLO that dispatch reissues against fresh sightings as the suspect
  vehicle moves.
- **Ambush** — the scene was bait. Deliberately much rarer than the rest.
- **Needs assistance** — the officer is outnumbered, away from the car.
- **False alarm** — a dead portable radio. Not every call is violence.

Suspects you arrest are handed to LSPDFR properly, so transport and the rest of the
arrest flow work as normal.

**Requirements**

- Grand Theft Auto V
- RAGE Plugin Hook
- LSPDFR 0.4.9
- .NET Framework 4.8

**Installation**

Extract the archive into your GTA V directory. You should end up with:

- `Plugins/LSPDFR/PatrolPulseCallouts.dll`
- `Plugins/LSPDFR/PatrolPulseCallouts.Core.dll`
- `Plugins/LSPDFR/PatrolPulseCallouts.ini`

Start GTA V through RAGE Plugin Hook and go on duty. Do not use RPH's `LoadPlugin`
command — this is an LSPDFR plugin and loads from `Plugins/LSPDFR`.

Successful startup writes this line to `RagePluginHook.log`:

```
[PatrolPulseCallouts] v0.1.0 initialized by LSPDFR; Abandoned Police Cruiser registered.
```

**Configuration**

`PatrolPulseCallouts.ini` controls the search geometry, the weighting of each outcome,
the chance paramedics revive a downed officer, and the dispatch scanner line. The scanner
line accepts your own recordings placed anywhere under `lspdfr/audio`, so you can replace
the dispatch call with a custom one without editing the plugin.

**About this release**

This is the first release. It has been built and tested against LSPDFR 0.4.9, and the
core behaviour has been played in game, but not every outcome has been exercised in a
full session yet. Bug reports with the relevant section of `RagePluginHook.log` are very
welcome and are the fastest way to get something fixed.
