# Changelog

All notable PatrolPulse Callouts changes are documented here.

## [Unreleased]

### Changed

- The officer now turns to face the player on approach and looks at them for the duration of the false-alarm dialogue instead of standing with their back turned or facing away during the conversation.

### Fixed

- The false-alarm outcome resolved and cleaned up the scene the instant the player pressed `Y`, deleting the officer mid-conversation before the 7-second dialogue subtitle finished. `ProcessFalseAlarm` now waits for the dialogue to play out before resolving, matching the delay pattern already used by the injured-officer EMS wait.

## [0.1.0] - 2026-08-15

### Added

- Initial `PatrolPulseCallouts.Lspdfr.Main : Plugin` lifecycle adapter.
- **Abandoned Police Cruiser** callout registration and complete investigation flow.
- Approximate last-known search area, cruiser inspection, and evidence discovery stages.
- Six hidden outcomes: foot pursuit, injured officer, abducted officer, infrequent ambush, officer needs assistance, and false alarm.
- LSPDFR pursuit integration for fleeing suspects and the abduction vehicle.
- Scene-safe EMS request for the injured-officer outcome.
- Validated INI settings for search geometry and outcome weights.
- Deterministic core smoke scenarios covering ordered discovery, resolution, outcome reachability, and ambush weighting.
- Installable release artifacts under `dist/Plugins/LSPDFR`.

### Fixed

- Callout registration silently failed on every load: LSPDFR calls `Plugin.Initialize()` before its own callout-manager singleton exists in this build, so the synchronous `Functions.RegisterCallout` call threw a `NullReferenceException` inside LSPDFR (confirmed via `RagePluginHook.log`, where `CalloutManager initialized` was logged after our registration attempt). Registration now retries on a `GameFiber` until LSPDFR's callout manager is ready.

### Removed

- The former Officer Down background detection and automatic response system.
- OfficerDown namespaces, assemblies, configuration, commands, and deployment paths.

### Known verification boundary

- Release compilation and core smoke scenarios pass.
- In-game loading and scenario behavior still require a restarted LSPDFR session before they can be claimed as verified.
