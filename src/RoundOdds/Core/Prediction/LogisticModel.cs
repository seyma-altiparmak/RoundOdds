using System.Text.Json;

namespace RoundOdds.Prediction;

/// <summary>
/// Logistic regression exported from the MATLAB project (tools/export_model.m):
/// p(T wins) = h(b + Σ w_i (f_i − mean_i) / std_i),  h(z) = 1 / (1 + e^−z).
/// </summary>
public sealed class LogisticModel : IRoundModel
{
    public const string EmbeddedResourceName = "RoundOdds.model.json";

    private readonly double[] _mean, _std, _weights;
    private readonly double _intercept;
    private readonly HashSet<string> _featureSet;
    private readonly string[] _features;

    public string Name { get; }
    public double TestAccuracy { get; }
    public IReadOnlyList<string> Features => _features;
    public string ReferenceMap { get; }

    private LogisticModel(string name, double accuracy, string[] features, double[] mean, double[] std,
                          double[] weights, double intercept, string referenceMap)
    {
        if (mean.Length != features.Length || std.Length != features.Length || weights.Length != features.Length)
            throw new InvalidDataException("model.json: mean, std and weights must have one value per feature");
        if (std.Any(s => s <= 0 || !double.IsFinite(s)))
            throw new InvalidDataException("model.json: every std must be a positive number");

        Name = name;
        TestAccuracy = accuracy;
        _features = features;
        _mean = mean;
        _std = std;
        _weights = weights;
        _intercept = intercept;
        ReferenceMap = referenceMap;
        _featureSet = new HashSet<string>(features);
    }

    public static LogisticModel Load(Stream json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        return new LogisticModel(
            name: r.GetProperty("name").GetString() ?? "",
            accuracy: r.GetProperty("test_accuracy").GetDouble(),
            features: r.GetProperty("features").EnumerateArray().Select(e => e.GetString()!).ToArray(),
            mean: Numbers(r, "mean"),
            std: Numbers(r, "std"),
            weights: Numbers(r, "weights"),
            intercept: r.GetProperty("intercept").GetDouble(),
            referenceMap: r.GetProperty("reference_map").GetString() ?? "de_inferno");
    }

    /// <summary>The model compiled into the executable.</summary>
    public static LogisticModel LoadEmbedded()
    {
        using var s = typeof(LogisticModel).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException($"embedded resource {EmbeddedResourceName} is missing");
        return Load(s);
    }

    public bool KnowsMap(string map) => map == ReferenceMap || _featureSet.Contains(FeatureBuilder.MapColumn(map));

    public double PredictT(IReadOnlyDictionary<string, double> features)
    {
        double z = _intercept;
        for (int i = 0; i < _features.Length; i++)
        {
            features.TryGetValue(_features[i], out double v);
            z += _weights[i] * (v - _mean[i]) / _std[i];
        }
        return Sigmoid(z);
    }

    private static double Sigmoid(double z) => 1.0 / (1.0 + Math.Exp(-z));

    private static double[] Numbers(JsonElement root, string name) =>
        root.GetProperty(name).EnumerateArray().Select(e => e.GetDouble()).ToArray();
}
