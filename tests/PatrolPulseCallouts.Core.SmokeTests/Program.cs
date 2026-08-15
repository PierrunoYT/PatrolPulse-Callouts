using PatrolPulseCallouts.Core;

var tests = new (string Name, Action Run)[]
{
    ("Discovery requires ordered player investigation", DiscoveryRequiresOrderedInvestigation),
    ("Scenario remains active until outcome resolves", ScenarioRequiresResolution),
    ("Default weights expose every outcome", EveryOutcomeIsSelectable),
    ("Ambush remains substantially infrequent", AmbushRemainsInfrequent),
    ("Invalid ambush weighting is rejected", InvalidAmbushWeightIsRejected)
};

var failures = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine("PASS " + test.Name);
    }
    catch (Exception exception)
    {
        failures++;
        Console.WriteLine("FAIL " + test.Name + ": " + exception.Message);
    }
}

if (failures != 0)
{
    Environment.ExitCode = 1;
    Console.WriteLine($"{failures} smoke scenario(s) failed.");
}
else
{
    Console.WriteLine($"All {tests.Length} PatrolPulse smoke scenarios passed.");
}

static void DiscoveryRequiresOrderedInvestigation()
{
    var machine = new CalloutStateMachine();
    machine.Update(new DiscoveryObservation { ClueInspected = true, OutcomeResolved = true });
    Equal(DiscoveryStage.SearchArea, machine.Stage, "Later observations must not skip the search area.");

    machine.Update(new DiscoveryObservation { CruiserLocated = true });
    Equal(DiscoveryStage.InspectCruiser, machine.Stage, "Cruiser discovery must lead to inspection.");
    machine.Update(new DiscoveryObservation { ClueInspected = true });
    Equal(DiscoveryStage.InspectCruiser, machine.Stage, "A clue cannot be consumed before cruiser inspection.");
    machine.Update(new DiscoveryObservation { CruiserInspected = true });
    Equal(DiscoveryStage.FindClue, machine.Stage, "Cruiser inspection must reveal the clue phase.");
    machine.Update(new DiscoveryObservation { ClueInspected = true });
    Equal(DiscoveryStage.Scenario, machine.Stage, "Clue inspection must begin the hidden scenario.");
}

static void ScenarioRequiresResolution()
{
    var machine = new CalloutStateMachine();
    machine.Update(new DiscoveryObservation { CruiserLocated = true });
    machine.Update(new DiscoveryObservation { CruiserInspected = true });
    machine.Update(new DiscoveryObservation { ClueInspected = true });
    machine.Update(new DiscoveryObservation());
    Equal(DiscoveryStage.Scenario, machine.Stage, "Scenario must remain active without a resolution signal.");
    machine.Update(new DiscoveryObservation { OutcomeResolved = true });
    Equal(DiscoveryStage.Resolved, machine.Stage, "Resolution signal must complete the callout.");
}

static void EveryOutcomeIsSelectable()
{
    var weights = new ScenarioWeights();
    var selector = new ScenarioSelector(weights);
    var selected = new HashSet<ScenarioKind>();
    for (var roll = 0; roll < weights.Total; roll++)
    {
        selected.Add(selector.Select(roll));
    }
    Equal(Enum.GetValues<ScenarioKind>().Length, selected.Count, "Every configured scenario must be reachable.");
}

static void AmbushRemainsInfrequent()
{
    var weights = new ScenarioWeights();
    weights.Validate();
    var nonAmbush = new[] { weights.FootPursuit, weights.OfficerInjured, weights.OfficerAbducted, weights.OfficerNeedsAssistance, weights.FalseAlarm };
    if (nonAmbush.Any(weight => weights.Ambush * 2 >= weight))
    {
        throw new InvalidOperationException("Ambush is not less than half of every non-ambush outcome.");
    }
}

static void InvalidAmbushWeightIsRejected()
{
    var weights = new ScenarioWeights { Ambush = 10, FalseAlarm = 15 };
    try
    {
        weights.Validate();
    }
    catch (InvalidOperationException)
    {
        return;
    }
    throw new InvalidOperationException("Unsafe ambush weighting was accepted.");
}

static void Equal<T>(T expected, T actual, string message) where T : notnull
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"{message} Expected {expected}, got {actual}.");
    }
}
