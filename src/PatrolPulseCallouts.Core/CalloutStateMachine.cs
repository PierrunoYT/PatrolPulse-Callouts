using System;

namespace PatrolPulseCallouts.Core
{
    public enum ScenarioKind
    {
        FootPursuit,
        OfficerInjured,
        OfficerAbducted,
        Ambush,
        OfficerNeedsAssistance,
        FalseAlarm
    }

    public enum DiscoveryStage
    {
        SearchArea,
        InspectCruiser,
        FindClue,
        Scenario,
        Resolved
    }

    public sealed class DiscoveryObservation
    {
        public bool CruiserLocated { get; set; }
        public bool CruiserInspected { get; set; }
        public bool ClueInspected { get; set; }
        public bool OutcomeResolved { get; set; }
    }

    public sealed class CalloutStateMachine
    {
        public DiscoveryStage Stage { get; private set; } = DiscoveryStage.SearchArea;

        public bool Update(DiscoveryObservation observation)
        {
            if (observation == null)
            {
                throw new ArgumentNullException(nameof(observation));
            }

            var previous = Stage;
            switch (Stage)
            {
                case DiscoveryStage.SearchArea:
                    if (observation.CruiserLocated)
                    {
                        Stage = DiscoveryStage.InspectCruiser;
                    }
                    break;
                case DiscoveryStage.InspectCruiser:
                    if (observation.CruiserInspected)
                    {
                        Stage = DiscoveryStage.FindClue;
                    }
                    break;
                case DiscoveryStage.FindClue:
                    if (observation.ClueInspected)
                    {
                        Stage = DiscoveryStage.Scenario;
                    }
                    break;
                case DiscoveryStage.Scenario:
                    if (observation.OutcomeResolved)
                    {
                        Stage = DiscoveryStage.Resolved;
                    }
                    break;
            }

            return previous != Stage;
        }
    }

    public sealed class ScenarioWeights
    {
        public int FootPursuit { get; set; } = 22;
        public int OfficerInjured { get; set; } = 22;
        public int OfficerAbducted { get; set; } = 18;
        public int Ambush { get; set; } = 5;
        public int OfficerNeedsAssistance { get; set; } = 18;
        public int FalseAlarm { get; set; } = 15;

        public int Total => FootPursuit + OfficerInjured + OfficerAbducted + Ambush + OfficerNeedsAssistance + FalseAlarm;

        public void Validate()
        {
            if (FootPursuit <= 0 || OfficerInjured <= 0 || OfficerAbducted <= 0
                || Ambush <= 0 || OfficerNeedsAssistance <= 0 || FalseAlarm <= 0)
            {
                throw new InvalidOperationException("Every scenario must remain selectable.");
            }

            var smallestNonAmbush = Math.Min(Math.Min(FootPursuit, OfficerInjured),
                Math.Min(Math.Min(OfficerAbducted, OfficerNeedsAssistance), FalseAlarm));
            if (Ambush * 2 >= smallestNonAmbush)
            {
                throw new InvalidOperationException("Ambush weight must be less than half of every non-ambush weight.");
            }
        }
    }

    public sealed class ScenarioSelector
    {
        private readonly ScenarioWeights weights;

        public ScenarioSelector(ScenarioWeights weights)
        {
            this.weights = weights ?? throw new ArgumentNullException(nameof(weights));
            weights.Validate();
        }

        public ScenarioKind Select(int roll)
        {
            if (roll < 0 || roll >= weights.Total)
            {
                throw new ArgumentOutOfRangeException(nameof(roll));
            }

            var boundary = weights.FootPursuit;
            if (roll < boundary) return ScenarioKind.FootPursuit;
            boundary += weights.OfficerInjured;
            if (roll < boundary) return ScenarioKind.OfficerInjured;
            boundary += weights.OfficerAbducted;
            if (roll < boundary) return ScenarioKind.OfficerAbducted;
            boundary += weights.Ambush;
            if (roll < boundary) return ScenarioKind.Ambush;
            boundary += weights.OfficerNeedsAssistance;
            if (roll < boundary) return ScenarioKind.OfficerNeedsAssistance;
            return ScenarioKind.FalseAlarm;
        }
    }
}
