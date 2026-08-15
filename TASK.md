# PatrolPulse v0.1 — Abandoned Police Cruiser

## Goal

Deliver one deep investigative LSPDFR callout. An officer has failed status checks; the player searches an approximate last-known area, discovers an abandoned cruiser, examines evidence, and responds to one hidden random outcome.

## Required progression

```text
Missing officer
    -> approximate last-known area
    -> search
    -> cruiser discovery
    -> vehicle inspection
    -> evidence discovery
    -> hidden scenario
    -> resolution
```

The callout must not reveal the selected scenario in notifications, subtitles, scanner audio, help text, or routine logs.

## Outcomes

1. Foot pursuit: locate the officer and assist with the suspect's apprehension.
2. Officer injured: secure the scene, locate the officer, and request EMS.
3. Officer abducted: follow a BOLO, locate the suspect vehicle, pursue it, and rescue the officer.
4. Ambush: armed suspects attack during the investigation; this outcome is deliberately uncommon.
5. Officer needs assistance: locate the officer confronting multiple suspects and intervene.
6. False alarm: locate the returning officer and establish a believable equipment failure.

## Acceptance criteria

- LSPDFR registers `AbandonedPoliceCruiser` through the exported `PatrolPulseCallouts.Lspdfr.Main : Plugin` lifecycle.
- The callout is spawned only after acceptance.
- The initial marker is an approximate search radius.
- Cruiser and clue discovery occur in order and cannot be skipped.
- One scenario is selected per accepted callout and remains stable.
- Every outcome remains selectable.
- Ambush weight remains less than half of each non-ambush outcome weight.
- Foot and vehicle pursuits use LSPDFR pursuit handles.
- EMS is requested only after the injured-officer scene is safe.
- Every outcome has a reachable Code 4 resolution.
- Decline, timeout, player death, setup failure, and normal completion all clean up owned entities, blips, and pursuits.
- Build and deterministic smoke scenarios pass with zero warnings and zero errors.
- In-game loading and behavior are claimed only after restarting LSPDFR and exercising the callout.
