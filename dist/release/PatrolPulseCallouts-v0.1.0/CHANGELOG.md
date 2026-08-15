# Changelog

All notable PatrolPulse Callouts changes are documented here.

## [0.1.0] - 2026-08-15

First release. One deep investigative LSPDFR callout.

### Added

- `PatrolPulseCallouts.Lspdfr.Main : Plugin` lifecycle adapter that registers the callout through LSPDFR's plugin contract, retrying until LSPDFR's callout manager is ready and re-registering after a plugin reload without duplicating itself.
- **Abandoned Police Cruiser**, an investigative callout driven by discovery rather than markers. An officer has failed status checks; the player searches an approximate last-known area, finds the abandoned cruiser, inspects it, and locates the officer's discarded radio on the ground before the incident develops.
- Six hidden outcomes, selected once per accepted callout and never named in player-facing text or routine logs: foot pursuit, officer down, officer abducted, an infrequent ambush, officer needs assistance, and false alarm.
- The downed officer may be revived. Paramedics work the scene and a weighted roll decides whether they bring him back; if they do he is transported by ambulance, and if they do not the outcome is fatal. The result is not known until EMS has finished working.
- A BOLO for the abducted officer that dispatch reissues against fresh sightings as the suspect vehicle moves, so a wandering vehicle stays findable.
- LSPDFR pursuit integration for the fleeing suspect and the abduction vehicle.
- EMS response gated on the scene being secure, waiting for the ambulance to actually reach the officer rather than on a fixed timer.
- Arrests are left to LSPDFR. A suspect the player has taken into custody is never removed by callout cleanup, so transport to jail proceeds normally.
- Entities that survive an outcome are dismissed back to the game at Code 4 rather than deleted, so nothing vanishes in front of the player, and a short grace period keeps the resolution readable before the scene is cleared.
- Validated INI settings for search geometry, outcome weights, officer survival chance, and the dispatch scanner line, including support for custom scanner audio placed anywhere under `lspdfr/audio`.
- Deterministic core smoke scenarios covering ordered discovery, resolution, outcome reachability, and ambush weighting.
- Installable release artifacts under `dist/Plugins/LSPDFR`, and versioned release folders and archives under `dist/release`.

### Removed

- The former Officer Down background detection and automatic response system, along with its namespaces, assemblies, configuration, commands, and deployment paths.

### Known verification boundary

- The release build completes with zero warnings and zero errors, and all core smoke scenarios pass.
- In-game sessions have exercised plugin registration, callout acceptance, the discovery chain, arrest handling, the false-alarm outcome, and the officer-down outcome.
- The changes made in response to those sessions have not themselves been re-confirmed in a restarted session, and the revival branch, the reissued BOLO, and the ambush outcome remain unverified in game.
