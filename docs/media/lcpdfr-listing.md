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

This asks about **game** versions, not LSPDFR. Leave it on **All Versions** — nothing here
is tied to a particular GTA V build.

## Screenshot

Upload `docs/media/release-card.png` in the attachment area.

## Special Features

```
Six hidden outcomes, Approximate search area instead of a marker, Ordered evidence discovery, Officer revival chance, Reissued BOLO, Configurable outcome weights, Custom dispatch scanner audio
```

## Optimized For

Leave blank. This is for naming other mods it is tuned to work with, and there are none.

## Credits

```
PierrunoYT — author
G17 Media / LSPDFR — LSPDFR API and stock scanner audio used for the dispatch call
LMS and MulleDK19 — RAGE Plugin Hook and its SDK
Anthropic Claude — AI assistance with the plugin code, the listing description, and the listing graphic
```

## Requires

Tick **RAGE Plugin Hook**, and **Other (See Description)** to cover LSPDFR itself, which is
not in the list. Do not tick Community Script Hook V .NET or GTALua — neither is used.

## Minimum LSPDFR Version

Scroll for **0.4.9** and pick it if present, otherwise **0.4**. It is built against 0.4.9
(build 9695) and relies on behaviour confirmed in that build.

## Maximum LSPDFR Version

Leave blank.

## Script/Plugin Type

**LSPDFR callout(s)**.

## Version number

Change the prefilled `1.0.0` to:

```
0.1.0
```

## AI disclosure — tick all three

All three apply to this project, and the form warns that inaccurate disclosure results in
file removal:

- **Description** — the listing text was AI-written.
- **Images** — the release card graphic was AI-generated.
- **Mod and Mod Content** — the plugin code was written with AI assistance.

### Reason

```
Anthropic's Claude was used as a coding assistant throughout. I set the design direction,
tested every build in game and reported the faults; the AI wrote and revised the C# — the
callout flow, outcome logic, cleanup and LSPDFR integration — and diagnosed problems from
RagePluginHook.log, including decompiling LSPDFR to find undocumented behaviour, such as
its scanner audio silently requiring a position on a road, and its medics only attending
peds flagged as dead.

The description on this page is also AI-written. The preview graphic is an HTML and CSS
layout written by the AI and rendered to PNG in a browser; no image-generation model was
used, and no third-party artwork is included.

Design decisions, in-game testing and final review are mine.
```

## Toggles

- **Hide AV false +ive** — leave off unless an antivirus actually flags the DLL.
- **Hide file on submission** — turn **on** if you want to verify the remaining outcomes in
  game before it goes public.
- **Disable comments and full reviews** — leave **off**. Comments are how bug reports arrive.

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
