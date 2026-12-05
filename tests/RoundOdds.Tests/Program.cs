// RoundOdds tests.
//   parity    <csgo_round_snapshots.csv> <parity.csv> <demo.json out>   C# vs MATLAB on every test moment, rebuilds the demo
//   scenarios <demo.json>                                              round flow, odd payloads, fuzzing, HTTP server
return args.FirstOrDefault() switch
{
    "parity" when args.Length == 4 => Parity.Run(args[1], args[2], args[3]),
    "scenarios" when args.Length == 2 => Scenarios.Run(args[1]),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("usage: RoundOdds.Tests parity <csv> <parity.csv> <demo.json> | scenarios <demo.json>");
    return 2;
}
