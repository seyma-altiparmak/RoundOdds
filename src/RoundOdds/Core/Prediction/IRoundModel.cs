namespace RoundOdds.Prediction;

/// <summary>
/// A model that turns one moment of a round into p(T wins the round).
/// The app only talks to this interface, so another model (e.g. the project's MISO neural network)
/// can be dropped in without touching the GSI or UI code.
/// </summary>
public interface IRoundModel
{
    string Name { get; }

    /// <summary>Accuracy on the held-out test rounds, shown in the window.</summary>
    double TestAccuracy { get; }

    /// <summary>Input names, in the dataset's vocabulary (fark_health, ct_weapon_ak47, map_de_dust2, ...).</summary>
    IReadOnlyList<string> Features { get; }

    /// <summary>The map that is encoded as "all map columns 0".</summary>
    string ReferenceMap { get; }

    bool KnowsMap(string map);

    /// <summary>Probability that T wins. Inputs that are missing count as 0.</summary>
    double PredictT(IReadOnlyDictionary<string, double> features);
}
