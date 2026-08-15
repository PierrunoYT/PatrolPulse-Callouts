# Changelog

All notable PatrolPulse Callouts changes are documented here.

## [Unreleased]

### Added

- The downed officer can now be revived. Once the paramedics have worked the scene, a weighted roll decides whether they bring him back; if they do he is resurrected and walked into the ambulance for transport, and if they do not the outcome remains fatal. The result is not known until EMS finishes working. The chance is configurable through `OfficerSurvivalChance`, which also allows the outcome to be forced either way.

### Changed

- The injured-officer outcome is now an officer-down outcome, and the officer is genuinely dead rather than a living ped posed as a casualty. The previous approach broke down at both ends: LSPDFR's medics filter on `IsDead` and ignored him, and because he was alive he stood up and walked away the moment the callout released him, immediately after dispatch announced EMS had taken over. As a real casualty he is attended by LSPDFR's own medics, so the staged treatment added in the previous commit is removed rather than competing with them for the same ped.
- The officer now turns to face the player on approach and looks at them for the duration of the false-alarm dialogue instead of standing with their back turned or facing away during the conversation.
- Evidence discovery is now a real search step: a discarded police radio is spawned as a physical prop roughly 14 m from the cruiser under a small search-radius blip, instead of an invisible trigger the player was already standing on after inspecting the vehicle.
- The injured officer uses a slumped scenario rather than a sunbathing pose.
- The ambush resolution now accounts for the missing officer instead of leaving the premise unanswered.
- An invalid scenario-weight block no longer discards the whole INI; the remaining settings are kept and only the weights fall back to defaults, with the reason logged.

### Fixed

- Arresting a suspect broke the arrest and stranded the player. Cuffing satisfied the outcome's resolution check, so the callout ended on the next tick and its cleanup deleted the suspect roughly 30 ms after the cuffs went on, aborting LSPDFR's arrest thread with `Suspect ceased to exist`. Transport, backup, and the remaining interactions were then unavailable and the player was left stuck. Cleanup now leaves any ped LSPDFR has taken over completely alone, and the callout will not tear down while a player interaction is running.
- Callouts ended on the same tick their outcome resolved, leaving no time to read the resolution before the scene was cleared. A short grace period now precedes teardown.
- The discarded police radio could hang in mid-air. It was created with the rest of the scene at acceptance, hundreds of metres from the player, where collision is not streamed and ground placement therefore has no surface to settle against. It is now created once the player reaches the cruiser, settled onto the ground, and frozen so physics cannot roll it out of its search area.
- The abducted-officer BOLO vehicle was effectively unfindable. The search area was pinned to where the vehicle first appeared, but the vehicle wanders at 18 m/s from 420-650 m away, so it had typically driven 700-1000 m by the time the player reached the area. Dispatch now reissues the BOLO against a fresh sighting every 25 seconds until the vehicle is located.
- The abducted-officer vehicle spawn was still positioned with `Vector3.Around`, which was missed when the other spawns were corrected, so its Z was displaced before the road snap.
- Paramedics ignored the injured officer even once they reached him. LSPDFR's medic task only attends peds whose `IsDead` flag is set, and the officer is deliberately alive and invincible so the player can rescue him — he only appears unresponsive because of his slumped scenario. A paramedic from the responding ambulance is now walked to the officer and plays a treatment scenario, after which the borrowed medic is handed back to LSPDFR.
- EMS never treated the injured officer. The outcome resolved on a fixed 12-second timer after the request, but the ambulance takes considerably longer to drive in, so the callout tore the scene down while the medics were still en route and deleted the patient. LSPDFR then logged `Aborting MedicInvestigate: There was nothing for the medics to do`. The outcome now waits for the ambulance to reach the officer and for a treatment window to pass, with a 90-second fallback.
- The suspect that can accompany the injured officer was tasked into combat with no weapon and charged the player bare-handed. It now carries a melee weapon, which keeps it a credible threat while remaining arrestable.
- Dispatch scanner audio stayed silent even after the audio names were corrected. `PlayScannerAudioUsingPosition` guards its entire body on `IS_POINT_ON_ROAD`, and the approximate search position it was given is deliberately offset from the road, so LSPDFR played nothing and logged nothing. The dispatch line is now announced from the nearest road position, falling back to the scene's vehicle node.
- No dispatch scanner audio played when the callout was offered. Two of the four audio names did not exist (`OFFICER_NEEDS_ASSISTANCE` and `UNITS_RESPOND_CODE_2`, against the actual `CRIME_OFFICER_IN_NEED_OF_ASSISTANCE` and `UNITS_RESPOND_CODE_02`); LSPDFR skips an unknown name and reports it as `PlayAction: Failed to find <NAME>`. The line is now built from verified names and is overridable through the new `DispatchScannerAudio` setting, which also accepts custom recordings placed under `lspdfr/audio`.
- The false-alarm outcome resolved and cleaned up the scene the instant the player pressed `Y`, deleting the officer mid-conversation before the 7-second dialogue subtitle finished. `ProcessFalseAlarm` now waits for the dialogue to play out before resolving, matching the delay pattern already used by the injured-officer EMS wait.
- Peds and props spawned at wrong heights, inside geometry, or in mid-air. `Vector3.Around` displaces the Z axis as well; scenario spawns now offset in 2D via `Around2D` and resolve onto walkable ground through `GET_SAFE_COORD_FOR_PED` with a `World.GetGroundZ` fallback. This affected the false-alarm, injured, assistance, and ambush spawns plus the pursuit suspect and BOLO center.
- Every entity the callout owned was deleted the moment a callout resolved, so the officer the player had just located, rescued, or treated vanished in front of them at Code 4. Surviving entities are now dismissed back to the game on a successful resolution; aborted callouts still delete everything.
- The false-alarm officer walked a straight line back to the cruiser and pushed into walls and other geometry. The walk now follows the navigation mesh.
- The abducted officer could never leave the suspect vehicle, because the exit task was reissued every tick and restarted the animation. It is now issued once.
- Help prompts were reissued every tick while the player stood in range, continuously restarting the help box. Repeats are now throttled.
- The officer-needs-assistance outcome could resolve over the officer's corpse, and could clear while the player was still driving to the scene. That officer is now protected until the scene is resolved, and resolution requires the player to be present.
- Concurrent registration attempts could both succeed and register the callout twice, doubling its selection weight. A generation counter now supersedes any pending attempt, and registration gives up with a log entry instead of retrying forever.
- The "no valid location" guard in `OnBeforeCalloutDisplayed` was unreachable because the street lookup silently fell back to the unvalidated candidate position.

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

- Callout registration failed on every load. LSPDFR invokes the plugin's initialization from inside its own `CalloutManager` constructor, before the manager singleton field is assigned, so the synchronous `Functions.RegisterCallout` call dereferenced null and threw inside LSPDFR. The `RagePluginHook.log` stack trace shows the throw reaching `Main.Start()` from `CalloutManager`'s own constructor, followed by `We have 3 callouts registered` — LSPDFR's built-ins only. Registration now retries on a `GameFiber` until that constructor has finished.

### Removed

- The former Officer Down background detection and automatic response system.
- OfficerDown namespaces, assemblies, configuration, commands, and deployment paths.

### Known verification boundary

- Release compilation and core smoke scenarios pass.
- In-game loading and scenario behavior still require a restarted LSPDFR session before they can be claimed as verified.
