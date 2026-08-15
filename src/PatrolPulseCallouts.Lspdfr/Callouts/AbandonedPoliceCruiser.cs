using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using LSPD_First_Response;
using LSPD_First_Response.Mod.API;
using LSPD_First_Response.Mod.Callouts;
using PatrolPulseCallouts.Core;
using Rage;
using Rage.Native;

namespace PatrolPulseCallouts.Lspdfr.Callouts
{
    [CalloutInfo("Abandoned Police Cruiser", CalloutProbability.Medium)]
    public sealed class AbandonedPoliceCruiser : Callout
    {
        private const int MaximumDurationMilliseconds = 20 * 60 * 1000;
        private static readonly Random Random = new Random();

        private const int HelpRepeatIntervalMilliseconds = 4000;
        private const int ResolutionGraceMilliseconds = 5000;
        private const int EmsOnSceneDistance = 35;
        private const int EmsTreatmentMilliseconds = 20000;
        private const int EmsTimeoutMilliseconds = 90000;
        private const int EmsOnSceneTimeoutMilliseconds = 45000;
        private const int BoloRefreshMilliseconds = 25000;
        private const float BoloSearchRadius = 200f;

        private readonly List<Ped> peds = new List<Ped>();
        private readonly List<Vehicle> vehicles = new List<Vehicle>();
        private readonly List<Rage.Object> props = new List<Rage.Object>();
        private readonly List<Blip> blips = new List<Blip>();
        private readonly CalloutStateMachine state = new CalloutStateMachine();

        private Configuration configuration;
        private ScenarioKind scenario;
        private Vector3 scenePosition;
        private Vector3 approximatePosition;
        private Vector3 cluePosition;
        private Vehicle cruiser;
        private Vehicle suspectVehicle;
        private Rage.Object clueProp;
        private Ped officer;
        private Ped suspect;
        private readonly List<Ped> hostileSuspects = new List<Ped>();
        private Blip searchBlip;
        private Blip clueBlip;
        private Blip objectiveBlip;
        private LHandle pursuit;
        private bool pursuitStarted;
        private bool scenarioStarted;
        private bool emsRequested;
        private bool emsOnScene;
        private bool medicApproaching;
        private bool medicTreating;
        private int emsArrivedAt;
        private int treatmentStartedAt;
        private int boloRefreshedAt;
        /// <summary>Owned by LSPDFR; never tracked, released, or deleted by this callout.</summary>
        private Vehicle ambulance;
        /// <summary>Owned by LSPDFR; never tracked, released, or deleted by this callout.</summary>
        private Ped medic;
        private bool attackStarted;
        private bool falseAlarmDialogueStarted;
        private bool officerFacingPlayer;
        private bool officerExitOrdered;
        private bool completedSuccessfully;
        private bool ending;
        private int acceptedAt;
        private int scenarioTimer;
        private int resolvedAt;
        private string lastHelpMessage;
        private int lastHelpAt;

        public override bool OnBeforeCalloutDisplayed()
        {
            configuration = PluginRuntime.Configuration;
            var player = Game.LocalPlayer.Character;
            if (!TryFindStreetPosition(player.Position.Around2D(550f, 900f), out scenePosition))
            {
                return false;
            }

            approximatePosition = scenePosition.Around2D(configuration.SearchRadius * 0.55f);
            CalloutPosition = approximatePosition;
            CalloutMessage = "Officer failed status checks";
            CalloutAdvisory = "Respond to the last-known area and determine the officer's status.";
            ShowCalloutAreaBlipBeforeAccepting(approximatePosition, configuration.SearchRadius);
            AddMinimumDistanceCheck(configuration.MinimumCalloutDistance, scenePosition);
            AddMaximumDistanceCheck(configuration.MaximumCalloutDistance, scenePosition);
            PlayDispatchAudio();
            return base.OnBeforeCalloutDisplayed();
        }

        public override bool OnCalloutAccepted()
        {
            try
            {
                var selector = new ScenarioSelector(configuration.ScenarioWeights);
                scenario = selector.Select(Random.Next(configuration.ScenarioWeights.Total));
                acceptedAt = Environment.TickCount;

                cruiser = Track(new Vehicle("police3", scenePosition, 0f));
                if (!Exists(cruiser))
                {
                    return false;
                }

                cruiser.IsPersistent = true;
                cruiser.IsEngineOn = true;
                cruiser.IsSirenOn = true;
                NativeFunction.Natives.SET_VEHICLE_DOOR_OPEN(cruiser, 0, false, false);

                // Far enough from the cruiser that locating it is a real search step rather than
                // something the player is already standing on after inspecting the vehicle.
                // The prop itself is created once the player reaches the scene; see SpawnClueProp.
                cluePosition = FindPedPosition(cruiser.GetOffsetPosition(new Vector3(0f, -14f, 0f)), 0f, 6f);

                searchBlip = Track(new Blip(approximatePosition, configuration.SearchRadius));
                searchBlip.Color = Color.Yellow;
                searchBlip.Alpha = 0.45f;
                searchBlip.Name = "Officer's Last-Known Area";
                searchBlip.EnableRoute(Color.Yellow);

                Game.DisplayNotification("~b~Dispatch:~s~ The officer's exact location is unknown. Search the highlighted area.");
                Main.Log("Abandoned Police Cruiser accepted; investigative scene created.");
                return base.OnCalloutAccepted();
            }
            catch (Exception exception)
            {
                Main.Log("Callout setup failed: " + exception);
                CleanUp();
                return false;
            }
        }

        public override void OnCalloutNotAccepted()
        {
            CleanUp();
            base.OnCalloutNotAccepted();
        }

        public override void Process()
        {
            base.Process();
            if (ending)
            {
                return;
            }

            try
            {
                var player = Game.LocalPlayer.Character;
                if (!Exists(player) || !player.IsAlive || Elapsed(acceptedAt) >= MaximumDurationMilliseconds)
                {
                    End();
                    return;
                }

                switch (state.Stage)
                {
                    case DiscoveryStage.SearchArea:
                        ProcessSearch(player);
                        break;
                    case DiscoveryStage.InspectCruiser:
                        ProcessCruiserInspection(player);
                        break;
                    case DiscoveryStage.FindClue:
                        ProcessClue(player);
                        break;
                    case DiscoveryStage.Scenario:
                        ProcessScenario(player);
                        break;
                    case DiscoveryStage.Resolved:
                        CompleteCallout();
                        break;
                }
            }
            catch (Exception exception)
            {
                Main.Log("Callout tick failed: " + exception);
                End();
            }
        }

        public override void End()
        {
            if (ending)
            {
                return;
            }

            ending = true;
            CleanUp();
            Main.Log("Abandoned Police Cruiser ended; owned resources released.");
            base.End();
        }

        private void ProcessSearch(Ped player)
        {
            if (!Exists(cruiser) || player.DistanceTo(cruiser) > 32f)
            {
                return;
            }

            state.Update(new DiscoveryObservation { CruiserLocated = true });
            SpawnClueProp();
            DeleteBlip(ref searchBlip);
            objectiveBlip = Track(new Blip(cruiser));
            objectiveBlip.Color = Color.Blue;
            objectiveBlip.Name = "Abandoned Police Cruiser";
            Game.DisplayNotification("~b~Dispatch:~s~ Cruiser located. Inspect the vehicle and immediate area.");
        }

        /// <summary>
        /// Creates the discarded radio once the player is at the scene.
        /// Ground placement needs streamed collision, and at acceptance the player is still several
        /// hundred metres away, so a prop created then is left hanging in mid-air. The prop is also
        /// frozen once settled, otherwise physics can roll it away from its blip or sink it.
        /// </summary>
        private void SpawnClueProp()
        {
            if (clueProp != null)
            {
                return;
            }

            clueProp = Track(new Rage.Object("prop_cs_hand_radio", cluePosition));
            if (!Exists(clueProp))
            {
                return;
            }

            clueProp.IsPersistent = true;

            var groundZ = World.GetGroundZ(cluePosition, false, false);
            if (groundZ.HasValue)
            {
                clueProp.Position = new Vector3(cluePosition.X, cluePosition.Y, groundZ.Value);
            }

            NativeFunction.Natives.PLACE_OBJECT_ON_GROUND_PROPERLY(clueProp);
            clueProp.IsVisible = true;
            clueProp.IsPositionFrozen = true;
            cluePosition = clueProp.Position;
        }

        private void ProcessCruiserInspection(Ped player)
        {
            if (!Exists(cruiser))
            {
                End();
                return;
            }

            if (player.DistanceTo(cruiser) <= 6f)
            {
                ShowHelp("Press ~y~Y~s~ to inspect the abandoned cruiser.");
                if (Game.IsKeyDown(Keys.Y))
                {
                    state.Update(new DiscoveryObservation { CruiserInspected = true });
                    DeleteBlip(ref objectiveBlip);
                    clueBlip = Track(new Blip(cluePosition, 12f));
                    clueBlip.Color = Color.Orange;
                    clueBlip.Alpha = 0.5f;
                    clueBlip.Name = "Possible Evidence";
                    Game.DisplayNotification("The open door and running equipment suggest a sudden departure. Search the surrounding ground for evidence.");
                }
            }
        }

        private void ProcessClue(Ped player)
        {
            if (player.DistanceTo(cluePosition) > 3.5f)
            {
                return;
            }

            ShowHelp("Press ~y~Y~s~ to examine the discarded police radio.");
            if (!Game.IsKeyDown(Keys.Y))
            {
                return;
            }

            state.Update(new DiscoveryObservation { ClueInspected = true });
            DeleteBlip(ref clueBlip);
            InitializeScenario();
        }

        private void InitializeScenario()
        {
            if (scenarioStarted)
            {
                return;
            }

            scenarioStarted = true;
            scenarioTimer = Environment.TickCount;
            switch (scenario)
            {
                case ScenarioKind.FootPursuit:
                    InitializeFootPursuit();
                    break;
                case ScenarioKind.OfficerInjured:
                    InitializeInjuredOfficer();
                    break;
                case ScenarioKind.OfficerAbducted:
                    InitializeAbduction();
                    break;
                case ScenarioKind.Ambush:
                    InitializeAmbush();
                    break;
                case ScenarioKind.OfficerNeedsAssistance:
                    InitializeAssistance();
                    break;
                case ScenarioKind.FalseAlarm:
                    InitializeFalseAlarm();
                    break;
            }
        }

        private void ProcessScenario(Ped player)
        {
            switch (scenario)
            {
                case ScenarioKind.FootPursuit:
                    ProcessFootPursuit(player);
                    break;
                case ScenarioKind.OfficerInjured:
                    ProcessInjuredOfficer(player);
                    break;
                case ScenarioKind.OfficerAbducted:
                    ProcessAbduction(player);
                    break;
                case ScenarioKind.Ambush:
                    ProcessAmbush(player);
                    break;
                case ScenarioKind.OfficerNeedsAssistance:
                    ProcessAssistance(player);
                    break;
                case ScenarioKind.FalseAlarm:
                    ProcessFalseAlarm(player);
                    break;
            }
        }

        private void InitializeFootPursuit()
        {
            var officerPosition = FindPedPosition(scenePosition, 95f, 145f);
            officer = SpawnOfficer(officerPosition);
            suspect = SpawnHostile("g_m_y_lost_01", FindPedPosition(officerPosition, 8f, 14f));
            if (!Exists(officer) || !Exists(suspect))
            {
                End();
                return;
            }

            NativeFunction.Natives.TASK_GO_TO_ENTITY(officer, suspect, -1, 5f, 3.2f, 1073741824, 0);
            NativeFunction.Natives.TASK_SMART_FLEE_PED(suspect, officer, 500f, -1, false, false);
            objectiveBlip = Track(new Blip(officerPosition, 55f));
            objectiveBlip.Color = Color.Yellow;
            objectiveBlip.Name = "Search for the Officer";
            Game.DisplayNotification("Distant shouting was reported nearby. Search on foot for the missing officer.");
        }

        private void ProcessFootPursuit(Ped player)
        {
            if (IsNeutralized(suspect))
            {
                ResolveOutcome("The suspect is no longer a threat and the officer is safe.");
                return;
            }

            if (!pursuitStarted && Exists(officer) && player.DistanceTo(officer) < 70f)
            {
                DeleteBlip(ref objectiveBlip);
                pursuit = Functions.CreatePursuit();
                Functions.AddPedToPursuit(pursuit, suspect);
                Functions.SetPursuitIsActiveForPlayer(pursuit, true);
                pursuitStarted = true;
                Game.DisplayNotification("~b~Dispatch:~s~ Officer located in a foot pursuit. Assist with the apprehension.");
            }

            if (pursuitStarted && !Functions.IsPursuitStillRunning(pursuit))
            {
                ResolveOutcome("The pursuit has concluded and the officer is accounted for.");
            }
        }

        private void InitializeInjuredOfficer()
        {
            var officerPosition = FindPedPosition(scenePosition, 65f, 105f);
            officer = SpawnOfficer(officerPosition);
            if (!Exists(officer))
            {
                End();
                return;
            }

            officer.Health = 35;
            officer.IsInvincible = true;
            NativeFunction.Natives.TASK_START_SCENARIO_IN_PLACE(officer, "WORLD_HUMAN_BUM_SLUMPED", 0, true);
            objectiveBlip = Track(new Blip(officerPosition, 45f));
            objectiveBlip.Color = Color.Yellow;
            objectiveBlip.Name = "Search for the Officer";

            if (Random.Next(100) < 55)
            {
                suspect = SpawnHostile("g_m_y_mexgoon_02", FindPedPosition(officerPosition, 35f, 55f));
                if (Exists(suspect))
                {
                    // Without this the suspect charges the player bare-handed, which reads as a bug
                    // rather than a threat. A melee weapon keeps the suspect arrestable.
                    suspect.Inventory.GiveNewWeapon("WEAPON_KNIFE", 1, true);
                }
            }

            Game.DisplayNotification("Signs of a confrontation lead away from the cruiser. Search the surrounding area.");
        }

        private void ProcessInjuredOfficer(Ped player)
        {
            if (Exists(suspect) && !attackStarted && player.DistanceTo(suspect) < 45f)
            {
                attackStarted = true;
                NativeFunction.Natives.TASK_COMBAT_PED(suspect, player, 0, 16);
            }

            if (!Exists(officer))
            {
                End();
                return;
            }

            if (player.DistanceTo(officer) > 7f)
            {
                return;
            }

            DeleteBlip(ref objectiveBlip);
            if (!IsNeutralized(suspect))
            {
                ShowHelp("Secure the scene before requesting medical aid.");
                return;
            }

            if (!emsRequested)
            {
                ShowHelp("Press ~y~Y~s~ to request EMS for the injured officer.");
                if (Game.IsKeyDown(Keys.Y))
                {
                    ambulance = Functions.RequestBackup(officer.Position, EBackupResponseType.Code3, EBackupUnitType.Ambulance, string.Empty, false, false);
                    emsRequested = true;
                    scenarioTimer = Environment.TickCount;
                    Game.DisplayNotification("~b~Dispatch:~s~ EMS is responding. Maintain scene security.");
                }
                return;
            }

            // The ambulance still has to drive to the scene. Resolving on a fixed timer removed the
            // officer before it arrived, and the medics then reported nothing to do.
            if (!emsOnScene)
            {
                if (Exists(ambulance) && ambulance.DistanceTo(officer) <= EmsOnSceneDistance)
                {
                    emsOnScene = true;
                    emsArrivedAt = Environment.TickCount;
                    medic = FindMedic();
                    Game.DisplayNotification("~b~Dispatch:~s~ Paramedics are on scene. Give them room to work.");
                }
                else if (Elapsed(scenarioTimer) >= EmsTimeoutMilliseconds)
                {
                    CompleteMedicalResponse("The officer has been handed over to responding medical units.");
                }
                return;
            }

            DirectMedicToOfficer();

            if ((medicTreating && Elapsed(treatmentStartedAt) >= EmsTreatmentMilliseconds)
                || Elapsed(emsArrivedAt) >= EmsOnSceneTimeoutMilliseconds)
            {
                CompleteMedicalResponse("Paramedics have taken over the officer's care.");
            }
        }

        /// <summary>
        /// Picks the paramedic closest to the officer out of the responding ambulance.
        /// The vehicle and its occupants belong to LSPDFR and are never released by this callout.
        /// </summary>
        private Ped FindMedic()
        {
            if (!Exists(ambulance) || !Exists(officer))
            {
                return null;
            }

            Ped closest = null;
            var closestDistance = float.MaxValue;
            var occupants = ambulance.Occupants;
            for (var index = 0; index < occupants.Length; index++)
            {
                var candidate = occupants[index];
                if (!Exists(candidate) || !candidate.IsAlive)
                {
                    continue;
                }

                var distance = candidate.DistanceTo(officer);
                if (distance < closestDistance)
                {
                    closest = candidate;
                    closestDistance = distance;
                }
            }

            return closest;
        }

        /// <summary>
        /// Walks the paramedic over to the officer and starts a treatment scenario.
        /// LSPDFR's own medics only attend peds whose <c>IsDead</c> flag is set. This officer is
        /// deliberately alive and invincible so the player can rescue him, and only looks
        /// unresponsive because of his slumped scenario, so LSPDFR skips him with
        /// "There was nothing for the medics to do". The treatment is therefore staged here.
        /// </summary>
        private void DirectMedicToOfficer()
        {
            if (medicTreating || !Exists(medic) || !Exists(officer))
            {
                return;
            }

            // Let LSPDFR's own dismount finish before taking over the ped.
            if (Exists(ambulance) && medic.IsInVehicle(ambulance, false))
            {
                return;
            }

            if (medic.DistanceTo(officer) > 2.5f)
            {
                if (!medicApproaching)
                {
                    NativeFunction.Natives.TASK_GO_TO_ENTITY(medic, officer, -1, 1.5f, 2f, 1073741824, 0);
                    medicApproaching = true;
                }
                return;
            }

            NativeFunction.Natives.TASK_TURN_PED_TO_FACE_ENTITY(medic, officer, 1000);
            NativeFunction.Natives.TASK_START_SCENARIO_IN_PLACE(medic, "CODE_HUMAN_MEDIC_TEND_TO_DEAD", 0, true);
            medicTreating = true;
            treatmentStartedAt = Environment.TickCount;
            Game.DisplayNotification("~b~Dispatch:~s~ A paramedic is treating the officer.");
        }

        private void CompleteMedicalResponse(string message)
        {
            if (Exists(officer))
            {
                officer.IsInvincible = false;
            }

            // Hand the borrowed medic back to LSPDFR rather than leaving our task on them.
            if (Exists(medic))
            {
                NativeFunction.Natives.CLEAR_PED_TASKS(medic);
            }

            ResolveOutcome(message);
        }

        private void InitializeAbduction()
        {
            var vehiclePosition = FindStreetPosition(scenePosition.Around2D(420f, 650f));
            suspectVehicle = Track(new Vehicle("stanier", vehiclePosition, 0f));
            if (!Exists(suspectVehicle))
            {
                End();
                return;
            }

            suspectVehicle.IsPersistent = true;
            suspect = SpawnHostile("g_m_y_ballaeast_01", vehiclePosition);
            officer = SpawnOfficer(vehiclePosition);
            if (!Exists(suspect) || !Exists(officer))
            {
                End();
                return;
            }

            suspect.WarpIntoVehicle(suspectVehicle, -1);
            officer.WarpIntoVehicle(suspectVehicle, 0);
            officer.IsInvincible = true;
            NativeFunction.Natives.TASK_VEHICLE_DRIVE_WANDER(suspect, suspectVehicle, 18f, 786603);

            ShowBoloArea(vehiclePosition.Around2D(90f));
            Game.DisplayNotification("~b~Dispatch:~s~ Evidence indicates another vehicle left the area. BOLO for a dark sedan occupied by two people.");
        }

        /// <summary>
        /// Moves the BOLO search area to a fresh sighting and restarts the route to it.
        /// </summary>
        private void ShowBoloArea(Vector3 center)
        {
            boloRefreshedAt = Environment.TickCount;
            DeleteBlip(ref objectiveBlip);
            objectiveBlip = Track(new Blip(center, BoloSearchRadius));
            objectiveBlip.Color = Color.Yellow;
            objectiveBlip.Alpha = 0.5f;
            objectiveBlip.Name = "BOLO Search Area";
            objectiveBlip.EnableRoute(Color.Yellow);
        }

        private void ProcessAbduction(Ped player)
        {
            if (!Exists(suspectVehicle) || !Exists(officer))
            {
                End();
                return;
            }

            if (!pursuitStarted && player.DistanceTo(suspectVehicle) < 90f)
            {
                DeleteBlip(ref objectiveBlip);
                objectiveBlip = Track(new Blip(suspectVehicle));
                objectiveBlip.Color = Color.Red;
                objectiveBlip.Name = "BOLO Vehicle";
                pursuit = Functions.CreatePursuit();
                Functions.AddPedToPursuit(pursuit, suspect);
                Functions.SetPursuitIsActiveForPlayer(pursuit, true);
                pursuitStarted = true;
                Game.DisplayNotification("~b~Dispatch:~s~ Possible match located. The vehicle is failing to yield.");
            }
            else if (!pursuitStarted && Elapsed(boloRefreshedAt) >= BoloRefreshMilliseconds)
            {
                // The suspect vehicle is wandering, so a search area fixed to where it was first
                // seen goes stale within seconds and the vehicle becomes effectively unfindable.
                ShowBoloArea(suspectVehicle.Position.Around2D(45f));
                Game.DisplayNotification("~b~Dispatch:~s~ Updated BOLO. The suspect vehicle was sighted again just now.");
            }

            if (!pursuitStarted || Functions.IsPursuitStillRunning(pursuit))
            {
                return;
            }

            if (player.DistanceTo(suspectVehicle) > 30f)
            {
                ShowHelp("Locate and secure the stopped vehicle to rescue the officer.");
                return;
            }

            if (officer.IsInVehicle(suspectVehicle, false))
            {
                // Issue the exit task once; re-tasking every tick restarts the animation
                // and the officer never actually leaves the vehicle.
                if (!officerExitOrdered)
                {
                    NativeFunction.Natives.TASK_LEAVE_VEHICLE(officer, suspectVehicle, 0);
                    officerExitOrdered = true;
                }
                ShowHelp("Secure the vehicle while the officer gets clear.");
                return;
            }

            officer.IsInvincible = false;
            ResolveOutcome("The abducted officer has been recovered safely.");
        }

        private void InitializeAmbush()
        {
            var first = SpawnHostile("g_m_y_salvagoon_01", FindPedPosition(scenePosition, 38f, 52f));
            var second = SpawnHostile("g_m_y_salvagoon_02", FindPedPosition(scenePosition, 45f, 65f));
            if (!Exists(first) || !Exists(second))
            {
                End();
                return;
            }

            first.Inventory.GiveNewWeapon("WEAPON_PISTOL", 120, true);
            second.Inventory.GiveNewWeapon("WEAPON_SAWNOFFSHOTGUN", 40, true);
            NativeFunction.Natives.TASK_COMBAT_PED(first, Game.LocalPlayer.Character, 0, 16);
            NativeFunction.Natives.TASK_COMBAT_PED(second, Game.LocalPlayer.Character, 0, 16);
            attackStarted = true;
            Game.DisplayNotification("Movement nearby—take cover!");
            Functions.RequestBackup(scenePosition, EBackupResponseType.Code3, EBackupUnitType.LocalUnit, string.Empty, false, false);
        }

        private void ProcessAmbush(Ped player)
        {
            if (AllHostilesNeutralized())
            {
                ResolveOutcome("The scene is secure. The missing officer has since been raised on another channel and is unharmed.");
            }
        }

        private void InitializeAssistance()
        {
            var officerPosition = FindPedPosition(scenePosition, 95f, 135f);
            officer = SpawnOfficer(officerPosition);
            if (!Exists(officer))
            {
                End();
                return;
            }

            // The officer is outnumbered and would usually be killed before the player can reach
            // them; invincibility is released once the scene is resolved.
            officer.IsInvincible = true;
            officer.Inventory.GiveNewWeapon("WEAPON_PISTOL", 120, true);
            for (var index = 0; index < 3; index++)
            {
                var hostile = SpawnHostile(index == 0 ? "g_m_y_famca_01" : "g_m_y_famdnf_01", FindPedPosition(officerPosition, 8f, 16f));
                if (Exists(hostile))
                {
                    hostile.Inventory.GiveNewWeapon(index == 0 ? "WEAPON_PISTOL" : "WEAPON_KNIFE", 80, true);
                    NativeFunction.Natives.TASK_COMBAT_PED(hostile, officer, 0, 16);
                }
            }
            NativeFunction.Natives.TASK_COMBAT_HATED_TARGETS_AROUND_PED(officer, 40f, 0);
            objectiveBlip = Track(new Blip(officerPosition, 55f));
            objectiveBlip.Color = Color.Yellow;
            objectiveBlip.Name = "Reported Disturbance";
            Game.DisplayNotification("Shouting and gunfire are coming from nearby. Locate the officer and assist.");
        }

        private void ProcessAssistance(Ped player)
        {
            if (!Exists(officer))
            {
                End();
                return;
            }

            if (player.DistanceTo(officer) < 65f)
            {
                DeleteBlip(ref objectiveBlip);
            }

            // Require the player at the scene; otherwise the officer can win the fight alone and
            // the callout clears while the player is still en route.
            if (AllHostilesNeutralized() && player.DistanceTo(officer) < 45f)
            {
                officer.IsInvincible = false;
                ResolveOutcome("All suspects are contained and the officer no longer needs assistance.");
            }
        }

        private void InitializeFalseAlarm()
        {
            var officerPosition = FindPedPosition(scenePosition, 85f, 125f);
            officer = SpawnOfficer(officerPosition);
            if (!Exists(officer))
            {
                End();
                return;
            }

            // Navigate the mesh rather than walking a straight line, which pushes the officer
            // into walls and other geometry on the way back to the cruiser.
            NativeFunction.Natives.TASK_FOLLOW_NAV_MESH_TO_COORD(officer, scenePosition.X, scenePosition.Y, scenePosition.Z, 1.4f, -1, 1f, false, 0f);
            objectiveBlip = Track(new Blip(officerPosition, 50f));
            objectiveBlip.Color = Color.Yellow;
            objectiveBlip.Name = "Faint Radio Signal";
            Game.DisplayNotification("A weak portable-radio transmission is breaking through nearby.");
        }

        private void ProcessFalseAlarm(Ped player)
        {
            if (!Exists(officer))
            {
                End();
                return;
            }

            if (falseAlarmDialogueStarted)
            {
                if (Elapsed(scenarioTimer) >= 7000)
                {
                    ResolveOutcome("The officer is safe; equipment failure caused the missed status checks.");
                }
                return;
            }

            if (player.DistanceTo(officer) > 7f)
            {
                officerFacingPlayer = false;
                return;
            }

            if (!officerFacingPlayer)
            {
                NativeFunction.Natives.TASK_TURN_PED_TO_FACE_ENTITY(officer, player, 1500);
                officerFacingPlayer = true;
            }

            DeleteBlip(ref objectiveBlip);
            ShowHelp("Press ~y~Y~s~ to speak with the officer.");
            if (Game.IsKeyDown(Keys.Y))
            {
                NativeFunction.Natives.TASK_LOOK_AT_ENTITY(officer, player, 7000, 0, 2);
                Game.DisplaySubtitle("~b~Officer:~s~ My portable died during a foot check. The cruiser radio must have failed too. I'm okay.", 7000);
                falseAlarmDialogueStarted = true;
                scenarioTimer = Environment.TickCount;
            }
        }

        private void ResolveOutcome(string message)
        {
            Game.DisplayNotification("~b~Dispatch:~s~ " + message);
            resolvedAt = Environment.TickCount;
            state.Update(new DiscoveryObservation { OutcomeResolved = true });
        }

        private void CompleteCallout()
        {
            // Hold the scene open long enough for the resolution to be read, and never tear down
            // while the player is mid-interaction with a suspect this callout owns. Ending during
            // an arrest deletes the suspect out from under LSPDFR, which aborts its arrest thread
            // with "Suspect ceased to exist" and leaves the player stuck in the animation.
            if (Elapsed(resolvedAt) < ResolutionGraceMilliseconds || IsAnyPedInPlayerInteraction())
            {
                return;
            }

            completedSuccessfully = true;
            Game.DisplayNotification("~g~Code 4.~s~ All units may clear the call.");
            End();
        }

        /// <summary>
        /// True while the player is running an LSPDFR interaction (cuffing, grabbing, frisking,
        /// arresting) on a ped this callout owns. These states are transient, unlike
        /// <see cref="Functions.IsPedArrested" />, which stays true through transport.
        /// </summary>
        private bool IsAnyPedInPlayerInteraction()
        {
            if (Functions.IsPlayerArresting())
            {
                return true;
            }

            for (var index = 0; index < peds.Count; index++)
            {
                var ped = peds[index];
                if (!Exists(ped))
                {
                    continue;
                }

                if (Functions.IsPedGettingArrested(ped) || Functions.IsPedBeingCuffed(ped)
                    || Functions.IsPedBeingGrabbed(ped) || Functions.IsPedBeingFrisked(ped))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True once LSPDFR has taken a ped over for its own arrest and transport flow. Such a ped
        /// belongs to LSPDFR's content manager and must not be deleted, dismissed, or otherwise
        /// touched by this callout.
        /// </summary>
        private static bool IsOwnedByLspdfr(Ped ped)
        {
            return Exists(ped)
                && (Functions.IsPedArrested(ped)
                    || Functions.IsPedGettingArrested(ped)
                    || Functions.IsPedBeingCuffed(ped)
                    || Functions.IsPedBeingGrabbed(ped)
                    || Functions.IsPedBeingFrisked(ped)
                    || Functions.IsPedStoppedByPlayer(ped));
        }

        private Ped SpawnOfficer(Vector3 position)
        {
            var ped = Track(new Ped("s_m_y_cop_01", position, 0f));
            if (Exists(ped))
            {
                ped.IsPersistent = true;
                Functions.SetPedAsCop(ped);
            }
            return ped;
        }

        private Ped SpawnHostile(string model, Vector3 position)
        {
            var ped = Track(new Ped(model, position, 0f));
            if (Exists(ped))
            {
                ped.IsPersistent = true;
                hostileSuspects.Add(ped);
            }
            return ped;
        }

        private bool AllHostilesNeutralized()
        {
            if (hostileSuspects.Count == 0)
            {
                return false;
            }

            for (var index = 0; index < hostileSuspects.Count; index++)
            {
                if (!IsNeutralized(hostileSuspects[index]))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsNeutralized(Ped ped)
        {
            return !Exists(ped) || !ped.IsAlive || NativeFunction.Natives.IS_PED_CUFFED<bool>(ped);
        }

        /// <summary>
        /// Plays the dispatch line for this callout.
        /// <see cref="Functions.PlayScannerAudioUsingPosition" /> guards on <c>IS_POINT_ON_ROAD</c>
        /// and plays nothing whatsoever — without logging — when the position fails that test. The
        /// approximate search position is deliberately offset from the road, so the nearest road to
        /// it is used instead, falling back to the scene position, which is always a vehicle node.
        /// </summary>
        private void PlayDispatchAudio()
        {
            var dispatchPosition = scenePosition;

            Vector3 nearestRoad;
            if (TryFindStreetPosition(approximatePosition, out nearestRoad) && IsOnRoad(nearestRoad))
            {
                dispatchPosition = nearestRoad;
            }

            if (!IsOnRoad(dispatchPosition))
            {
                Main.Log("Dispatch audio skipped; no road position available for the scanner.");
                return;
            }

            Functions.PlayScannerAudioUsingPosition(configuration.DispatchScannerAudio, dispatchPosition);
        }

        private static bool IsOnRoad(Vector3 position)
        {
            return NativeFunction.Natives.IS_POINT_ON_ROAD<bool>(position.X, position.Y, position.Z, 0);
        }

        private static bool TryFindStreetPosition(Vector3 candidate, out Vector3 result)
        {
            float heading;
            return NativeFunction.Natives.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING<bool>(candidate.X, candidate.Y, candidate.Z,
                out result, out heading, 1, 3f, 0f);
        }

        private static Vector3 FindStreetPosition(Vector3 candidate)
        {
            Vector3 streetPosition;
            return TryFindStreetPosition(candidate, out streetPosition) ? streetPosition : candidate;
        }

        /// <summary>
        /// Picks a walkable position around <paramref name="center" />.
        /// <see cref="Vector3.Around(float,float)" /> also displaces the Z axis, which can place a ped
        /// inside geometry or in mid-air, so the offset is taken in 2D and then resolved onto the ground.
        /// </summary>
        private static Vector3 FindPedPosition(Vector3 center, float minimumDistance, float maximumDistance)
        {
            var candidate = center.Around2D(minimumDistance, maximumDistance);

            // No managed equivalent exists for "nearest position a ped can stand on".
            Vector3 safePosition;
            if (NativeFunction.Natives.GET_SAFE_COORD_FOR_PED<bool>(candidate.X, candidate.Y, center.Z, true, out safePosition, 16))
            {
                return safePosition;
            }

            var groundZ = World.GetGroundZ(new Vector3(candidate.X, candidate.Y, center.Z + 25f), false, false);
            return groundZ.HasValue ? new Vector3(candidate.X, candidate.Y, groundZ.Value) : candidate;
        }

        /// <summary>
        /// Re-issues help text only periodically. LSPDFR calls <see cref="Process" /> every tick, and
        /// displaying the same help box each tick restarts it continuously.
        /// </summary>
        private void ShowHelp(string message)
        {
            if (lastHelpMessage == message && Elapsed(lastHelpAt) < HelpRepeatIntervalMilliseconds)
            {
                return;
            }

            lastHelpMessage = message;
            lastHelpAt = Environment.TickCount;
            Game.DisplayHelp(message);
        }

        private T Track<T>(T entity) where T : Entity
        {
            var ped = entity as Ped;
            if (ped != null)
            {
                peds.Add(ped);
            }
            var vehicle = entity as Vehicle;
            if (vehicle != null)
            {
                vehicles.Add(vehicle);
            }
            var prop = entity as Rage.Object;
            if (prop != null)
            {
                props.Add(prop);
            }
            return entity;
        }

        private Blip Track(Blip blip)
        {
            blips.Add(blip);
            return blip;
        }

        private void CleanUp()
        {
            if (pursuitStarted && Functions.IsPursuitStillRunning(pursuit))
            {
                Functions.ForceEndPursuit(pursuit);
            }

            for (var index = 0; index < blips.Count; index++)
            {
                if (blips[index] != null && blips[index].Exists())
                {
                    blips[index].Delete();
                }
            }
            blips.Clear();

            for (var index = 0; index < peds.Count; index++)
            {
                Release(peds[index]);
            }
            peds.Clear();

            for (var index = 0; index < vehicles.Count; index++)
            {
                Release(vehicles[index]);
            }
            vehicles.Clear();

            for (var index = 0; index < props.Count; index++)
            {
                Release(props[index]);
            }
            props.Clear();
        }

        /// <summary>
        /// Releases an owned entity. After a successful resolution the player is standing in the scene,
        /// so surviving entities are handed back to the game instead of being deleted in front of them;
        /// aborted callouts still delete everything immediately.
        /// </summary>
        private void Release(Entity entity)
        {
            if (!Exists(entity))
            {
                return;
            }

            // A suspect the player has arrested belongs to LSPDFR's transport flow. Deleting it
            // aborts that flow and strands the player, so leave it entirely alone.
            if (IsOwnedByLspdfr(entity as Ped))
            {
                return;
            }

            if (completedSuccessfully && entity.IsAlive)
            {
                entity.Dismiss();
                return;
            }

            entity.Delete();
        }

        private void DeleteBlip(ref Blip blip)
        {
            if (blip != null)
            {
                blips.Remove(blip);
                if (blip.Exists())
                {
                    blip.Delete();
                }
            }
            blip = null;
        }

        private static bool Exists(Entity entity)
        {
            return entity != null && entity.Exists();
        }

        private static int Elapsed(int startedAt)
        {
            return unchecked(Environment.TickCount - startedAt);
        }
    }
}
