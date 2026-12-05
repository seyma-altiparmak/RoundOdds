using System.Text.Json;
using System.Text.Json.Nodes;
using RoundOdds.Gsi;
using RoundOdds.Prediction;

/// <summary>
/// 1) Every test-set moment: C# features + model vs MATLAB's probability.
/// 2) The same moment as a CS2 GSI payload read back by <see cref="RoundTracker"/>: the same probability again.
/// 3) Writes the app's demo (three test-set rounds with a plant and a big swing) as GSI payloads.
/// </summary>
public static class Parity
{
    private const double DirectTolerance = 1e-9, GsiTolerance = 1e-6;

    public static int Run(string csvPath, string parityPath, string demoOut)
    {
        var model = LogisticModel.LoadEmbedded();
        var features = new FeatureBuilder(model);
        var data = new Dataset(csvPath);
        var rows = ParityRow.Load(parityPath);

        int correct = 0, throughGsi = 0, notRepresentable = 0;
        double maxDirect = 0, maxGsi = 0;
        foreach (var r in rows)
        {
            var moment = data.Row(r.CsvRow);
            double direct = model.PredictT(features.Build(moment));
            maxDirect = Math.Max(maxDirect, Math.Abs(direct - r.MatlabPT));
            if ((direct >= 0.5 ? 1 : 0) == r.Label) correct++;

            var payload = GsiSynth.Build(moment);
            if (payload == null) { notRepresentable++; continue; }
            var snap = Read(new RoundTracker(model), payload);
            if (snap.Status != RoundStatus.Live || snap.PT is not double viaGsi)
                throw new Exception($"row {r.CsvRow}: status {snap.Status}");
            maxGsi = Math.Max(maxGsi, Math.Abs(viaGsi - r.MatlabPT));
            throughGsi++;
        }

        Console.WriteLine($"moments: {rows.Count}, test accuracy {(double)correct / rows.Count:F4}");
        Console.WriteLine($"direct features vs MATLAB: max |dp| = {maxDirect:E2}");
        Console.WriteLine($"through GSI payloads:      max |dp| = {maxGsi:E2} ({throughGsi} moments, {notRepresentable} not representable)");
        bool ok = maxDirect < DirectTolerance && maxGsi < GsiTolerance && throughGsi > 0.95 * rows.Count;
        Console.WriteLine(ok ? "PARITY OK" : "PARITY FAILED");

        WriteDemo(model, features, data, rows, demoOut);
        return ok ? 0 : 1;
    }

    private static RoundSnapshot Read(RoundTracker t, JsonNode payload)
    {
        using var doc = JsonDocument.Parse(payload.ToJsonString());
        return t.Update(doc.RootElement, DateTime.Now);
    }

    private static void WriteDemo(IRoundModel model, FeatureBuilder features, Dataset data, List<ParityRow> rows, string path)
    {
        const int FreezeMs = 2500, StepMs = 2200, OverMs = 4000, Rounds = 3;
        bool Interesting(List<int> round)
        {
            var moments = round.Select(data.Row).ToList();
            if (round.Count < 5 || moments.Any(m => GsiSynth.Build(m) == null)) return false;
            if (!moments.Any(m => m.BombPlanted) || !model.KnowsMap(moments[0].Map)) return false;
            var p = moments.Select(m => model.PredictT(features.Build(m))).ToList();
            return p.Max() - p.Min() > 0.6;
        }

        var chosen = rows.GroupBy(r => r.Round).Select(g => g.Select(r => r.CsvRow).ToList())
                         .Where(Interesting).Take(Rounds).ToList();
        var steps = new JsonArray();
        JsonObject Step(int ms, JsonObject payload) => new() { ["ms"] = ms, ["payload"] = payload };
        foreach (var round in chosen)
        {
            var first = data.Row(round[0]);
            steps.Add(Step(FreezeMs, GsiSynth.Build(first with { BombPlanted = false }, "freezetime")!));
            foreach (var row in round) steps.Add(Step(StepMs, GsiSynth.Build(data.Row(row))!));
            steps.Add(Step(OverMs, GsiSynth.Build(data.Row(round[^1]), "over", data.Winner(round[^1]))!));
        }
        File.WriteAllText(path, steps.ToJsonString());
        Console.WriteLine($"demo: {chosen.Count} rounds, {steps.Count} steps → {path}");
    }
}
