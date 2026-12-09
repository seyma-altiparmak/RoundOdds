using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoundOdds.App;
using RoundOdds.Cs2;
using RoundOdds.Gsi;
using RoundOdds.Prediction;
using RoundOdds.Server;

/// <summary>Behaviour tests: a whole round, odd and hostile payloads, fuzzing, the HTTP server, settings, config file.</summary>
public static class Scenarios
{
    private static readonly List<string> Failures = new();
    private static int _passed;

    private static void Check(bool ok, string name, string detail = "")
    {
        if (ok) _passed++;
        else Failures.Add(name + (detail.Length > 0 ? " → " + detail : ""));
    }

    public static int Run(string demoPath)
    {
        var model = LogisticModel.LoadEmbedded();
        var demo = JsonNode.Parse(File.ReadAllText(demoPath))!.AsArray();
        JsonObject Live() => (JsonObject)demo.First(s => (string)s!["payload"]!["round"]!["phase"]! == "live")!["payload"]!.DeepClone();

        void Section(string name, Action test)
        {
            try { test(); }
            catch (Exception e) { Check(false, name + " crashed", e.GetType().Name + ": " + e.Message); }
        }
        Section("round flow", () => RoundFlow(model, Live));
        Section("phases", () => Phases(model, Live));
        Section("bomb clock", () => BombClockCases(model, Live));
        Section("odd payloads", () => OddPayloads(model, Live));
        Section("fuzz", () => Fuzz(model, Live));
        Section("model direction", () => ModelDirection(model, Live));
        Section("settings", Settings);
        Section("gsi config file", ConfigFile);
        Section("demo player", () => DemoPlayerCases(model));
        Section("http", () => Http(model, Live).GetAwaiter().GetResult());

        Console.WriteLine($"scenarios: {_passed} passed, {Failures.Count} failed");
        foreach (var f in Failures) Console.WriteLine("  FAIL " + f);
        return Failures.Count == 0 ? 0 : 1;
    }

    private static RoundSnapshot Read(RoundTracker t, JsonNode payload, DateTime? now = null)
    {
        using var d = JsonDocument.Parse(payload.ToJsonString());
        return t.Update(d.RootElement, now ?? DateTime.Now);
    }

    private static RoundSnapshot ReadFresh(IRoundModel m, JsonNode payload) => Read(new RoundTracker(m), payload);

    // ---------- a whole round: freeze → live → plant → defuse → over → next freeze ----------
    private static void RoundFlow(IRoundModel m, Func<JsonObject> live)
    {
        var t = new RoundTracker(m);
        var t0 = new DateTime(2026, 12, 5, 12, 0, 0);
        var p = live();
        p["round"]!["phase"] = "freezetime";
        p["phase_countdowns"]!["phase"] = "freezetime";
        Check(Read(t, p, t0).Status == RoundStatus.BuyTime, "freeze → BuyTime");

        var s1 = Read(t, live(), t0.AddSeconds(20));
        Check(s1.Status == RoundStatus.Live && s1.PT is > 0 and < 1, "live → prediction");
        Check(s1.LastPT == s1.PT, "lastPT follows live");

        p = live();
        p["round"]!["bomb"] = "planted";
        p["phase_countdowns"]!["phase"] = "bomb";
        p["phase_countdowns"]!["phase_ends_in"] = "35.0";
        var s2 = Read(t, p, t0.AddSeconds(30));
        Check(s2.BombPlanted && Math.Abs(s2.TimeLeft - 35) < 1e-6, "plant: time_left = bomb timer", $"{s2.TimeLeft}");

        // during a defuse, phase_ends_in is the DEFUSE timer: the bomb clock must keep running from the plant
        p["phase_countdowns"]!["phase"] = "defuse";
        p["phase_countdowns"]!["phase_ends_in"] = "10.0";
        p["bomb"] = new JsonObject { ["state"] = "defusing", ["countdown"] = "10.0" };
        var s3 = Read(t, p, t0.AddSeconds(33));
        Check(Math.Abs(s3.TimeLeft - 32) < 1e-6, "defuse: bomb clock keeps running (35 − 3 = 32)", $"{s3.TimeLeft}");

        p = live();
        p["round"]!["phase"] = "over";
        p["round"]!["win_team"] = "CT";
        p["round"]!["bomb"] = "defused";
        p["map"]!["team_ct"]!["score"] = 2;   // the score goes up at the same moment
        var s4 = Read(t, p, t0.AddSeconds(35));
        Check(s4.Status == RoundStatus.RoundOver && s4.Winner == "CT", "over → winner");
        Check(s4.LastPT == s3.PT, "over keeps the last live prediction", $"{s4.LastPT} vs {s3.PT}");

        p = live();
        p["round"]!["phase"] = "freezetime";
        Check(Read(t, p, t0.AddSeconds(42)).LastPT == null, "next freeze forgets the old round");
        var s6 = Read(t, live(), t0.AddSeconds(60));
        Check(!s6.BombPlanted && s6.TimeLeft > 40, "new round: no stale bomb clock", $"{s6.TimeLeft}");
    }

    private static void Phases(IRoundModel m, Func<JsonObject> live)
    {
        var p = live(); p["map"]!["phase"] = "warmup";
        Check(ReadFresh(m, p).Status == RoundStatus.NotInMatch, "warmup → NotInMatch");
        p = live(); p["map"]!["phase"] = "gameover";
        Check(ReadFresh(m, p).Status == RoundStatus.NotInMatch, "gameover → NotInMatch");
        Check(ReadFresh(m, new JsonObject { ["provider"] = new JsonObject { ["appid"] = 730 } }).Status == RoundStatus.NotInMatch,
              "menu (only provider) → NotInMatch");

        p = live(); p.Remove("allplayers");   // playing yourself: CS2 sends "player", not "allplayers"
        p["player"] = new JsonObject { ["team"] = "CT", ["state"] = new JsonObject { ["health"] = 100 } };
        Check(ReadFresh(m, p).Status == RoundStatus.NoObserverData, "player mode → NoObserverData");

        p = live(); p["map"]!["name"] = "de_ancient";
        var s = ReadFresh(m, p);
        Check(s.Status == RoundStatus.Live && !s.MapKnown, "unknown map → still predicts, flagged");
        p = live(); p["map"]!["name"] = "de_inferno";
        Check(ReadFresh(m, p).MapKnown, "reference map counts as known");

        p = live(); p["map"]!["phase"] = "intermission"; p["round"]!["phase"] = "over"; p["round"]!["win_team"] = "T";
        Check(ReadFresh(m, p).Status == RoundStatus.RoundOver, "halftime → RoundOver");
    }

    private static void BombClockCases(IRoundModel m, Func<JsonObject> live)
    {
        var t0 = DateTime.Now;
        var p = live();
        p["round"]!["bomb"] = "planted";
        p["phase_countdowns"]!["phase"] = "live";
        p["phase_countdowns"]!["phase_ends_in"] = "50";
        p["bomb"] = new JsonObject { ["state"] = "planted", ["countdown"] = "38.5" };
        Check(Math.Abs(Read(new RoundTracker(m), p, t0).TimeLeft - 38.5) < 1e-6, "bomb.countdown used when the phase is not 'bomb'");

        var t = new RoundTracker(m);
        p = live(); p["round"]!["bomb"] = "planted"; p.Remove("phase_countdowns");
        Read(t, p, t0);
        Check(Math.Abs(Read(t, p, t0.AddSeconds(5)).TimeLeft - 35) < 1e-6, "no timer from CS2: own 40 s clock");
        Check(Read(t, p, t0.AddSeconds(100)).TimeLeft == 0, "bomb clock never negative");

        var clock = new BombClock();
        Check(Math.Abs(clock.SecondsLeft(40.03, t0) - 40.03) < 1e-9, "dataset's 40.03 s is kept");
    }

    private static void OddPayloads(IRoundModel m, Func<JsonObject> live)
    {
        JsonNode FirstPlayer(JsonObject p) => p["allplayers"]!.AsObject().First().Value!;
        JsonObject FirstWeapons(JsonObject p) => (JsonObject)FirstPlayer(p)["weapons"]!;
        var cases = new Dictionary<string, Action<JsonObject>>
        {
            ["numbers as strings"] = p => { foreach (var pl in p["allplayers"]!.AsObject()) pl.Value!["state"]!["health"] = pl.Value["state"]!["health"]!.ToString(); },
            ["NaN time"] = p => p["phase_countdowns"]!["phase_ends_in"] = "NaN",
            ["Infinity health"] = p => FirstPlayer(p)["state"]!["health"] = "Infinity",
            ["huge money"] = p => FirstPlayer(p)["state"]!["money"] = 1e300,
            ["negative health"] = p => FirstPlayer(p)["state"]!["health"] = -50,
            ["weapons as array"] = p => FirstPlayer(p)["weapons"] = new JsonArray(1, 2),
            ["state missing"] = p => FirstPlayer(p).AsObject().Remove("state"),
            ["allplayers empty"] = p => p["allplayers"] = new JsonObject(),
            ["allplayers is array"] = p => p["allplayers"] = new JsonArray(),
            ["team is a number"] = p => FirstPlayer(p)["team"] = 5,
            ["map name is a number"] = p => p["map"]!["name"] = 7,
            ["score as string"] = p => p["map"]!["team_ct"]!["score"] = "3",
            ["score huge"] = p => p["map"]!["team_ct"]!["score"] = 1e20,
            ["round is a string"] = p => p["round"] = "live",
            ["weapon without name"] = p => FirstWeapons(p)["weapon_9"] = new JsonObject { ["type"] = "Rifle" },
            ["grenade ammo as string"] = p => FirstWeapons(p)["weapon_9"] = new JsonObject { ["name"] = "weapon_flashbang", ["type"] = "Grenade", ["ammo_reserve"] = "2" },
            ["taser (not in the data)"] = p => FirstWeapons(p)["weapon_9"] = new JsonObject { ["name"] = "weapon_taser", ["type"] = "" },
            ["11 players"] = p => p["allplayers"]!["x"] = FirstPlayer(p).DeepClone(),
        };
        foreach (var (name, change) in cases)
        {
            var p = live();
            change(p);
            var s = ReadFresh(m, p);
            Check((s.PT == null || double.IsFinite(s.PT.Value)) && double.IsFinite(s.TimeLeft), "odd: " + name, $"PT={s.PT} TL={s.TimeLeft}");
            Check(SnapshotJson.Serialize(s).Length > 0, "odd json: " + name);
        }

        var neg = live();
        FirstPlayer(neg)["state"]!["health"] = -50;
        var negSnap = ReadFresh(m, neg);
        Check(negSnap.CtAlive + negSnap.TAlive == 9, "negative health counts as dead", $"{negSnap.CtAlive}+{negSnap.TAlive}");
    }

    private static void Fuzz(IRoundModel m, Func<JsonObject> live)
    {
        var rnd = new Random(515);
        int crashes = 0;
        string first = "";
        JsonNode? Junk(int depth) => rnd.Next(8) switch
        {
            0 => null,
            1 => rnd.NextDouble() * 1e6 - 5e5,
            2 => "x" + rnd.Next(),
            3 => rnd.Next(2) == 0,
            4 => (rnd.NextDouble() * 200).ToString(System.Globalization.CultureInfo.InvariantCulture),
            5 when depth < 3 => new JsonObject { ["a"] = Junk(depth + 1) },
            6 when depth < 3 => new JsonArray(Junk(depth + 1)),
            _ => rnd.Next(-5, 300),
        };
        void Mutate(JsonNode n, int depth)
        {
            if (n is not JsonObject o) return;
            foreach (var key in o.Select(kv => kv.Key).ToList())
            {
                if (rnd.NextDouble() < 0.06) o[key] = Junk(depth);
                else if (rnd.NextDouble() < 0.03) o.Remove(key);
                else if (o[key] != null) Mutate(o[key]!, depth + 1);
            }
        }
        for (int i = 0; i < 20000; i++)
        {
            var p = live();
            Mutate(p, 0);
            try
            {
                var s = ReadFresh(m, p);
                SnapshotJson.Serialize(s);
                if (s.PT is double v && !double.IsFinite(v)) throw new Exception("non-finite PT");
            }
            catch (Exception e) { crashes++; if (first == "") first = e.GetType().Name + ": " + e.Message; }
        }
        Check(crashes == 0, "fuzz: 20,000 mutated payloads", $"{crashes} crashes, first: {first}");
    }

    private static void ModelDirection(IRoundModel m, Func<JsonObject> live)
    {
        double PTWithoutOne(string team)
        {
            var p = live();
            var player = p["allplayers"]!.AsObject().First(kv => (string?)kv.Value!["team"] == team).Value!;
            player["state"]!["health"] = 0;
            player["weapons"] = new JsonObject();
            return ReadFresh(m, p).PT!.Value;
        }
        double baseline = ReadFresh(m, live()).PT!.Value;
        double tDies = PTWithoutOne("T"), ctDies = PTWithoutOne("CT");
        Check(tDies < baseline, "a T dies → p(T) goes down", $"{baseline:F3} → {tDies:F3}");
        Check(ctDies > baseline, "a CT dies → p(T) goes up", $"{baseline:F3} → {ctDies:F3}");
    }

    private static void Settings()
    {
        string dir = Path.Combine(Path.GetTempPath(), "roundodds-test-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(dir, "settings.json");
        try
        {
            var store = new SettingsStore(file);
            var s = store.Load();
            Check(File.Exists(file) && s.Token.Length == 24 && s.Port == AppSettings.DefaultPort, "first run writes defaults + token");
            s.Compact = true; s.OverlayLang = "tr";
            store.Save(s);
            var again = store.Load();
            Check(again.Token == s.Token && again.Compact && again.OverlayLang == "tr", "settings round-trip");
            File.WriteAllText(file, "{ broken");
            Check(store.Load().Token.Length == 24, "broken settings file → defaults");
            File.WriteAllText(file, "{\"Port\": 80, \"OverlayLang\": \"xx\", \"Token\": \"abc\"}");
            var fixedUp = store.Load();
            Check(fixedUp.Port == AppSettings.DefaultPort && fixedUp.OverlayLang == "" && fixedUp.Token == "abc", "invalid values normalized");
            Check(OverlayUrl.For(new AppSettings { Port = 3515, Compact = true, HideBuyTime = true, OverlayLang = "en" })
                  == "http://127.0.0.1:3515/overlay?lang=en&size=compact&buy=hide", "overlay URL with options");
            Check(OverlayUrl.For(new AppSettings { Port = 3515, OverlayTheme = "neon" })
                  == "http://127.0.0.1:3515/overlay?theme=neon", "overlay URL with theme");
            s.OverlayTheme = "light";
            store.Save(s);
            Check(store.Load().OverlayTheme == "light", "overlay theme round-trip");
            File.WriteAllText(file, "{\"OverlayTheme\": \"pink\", \"Token\": \"abc\"}");
            Check(store.Load().OverlayTheme == "", "unknown overlay theme → default");
            string html = System.Text.Encoding.UTF8.GetString(Resources.Bytes(Resources.OverlayHtml));
            Check(OverlayTheme.Codes.Where(c => c != "").All(c => html.Contains("html.theme-" + c) && html.Contains($"'{c}'")),
                  "every theme in the list exists in overlay.html");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    private static void ConfigFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "roundodds-cfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "a"));
        Directory.CreateDirectory(Path.Combine(dir, "b"));
        try
        {
            var folders = new[] { Path.Combine(dir, "a"), Path.Combine(dir, "b") };
            var cfg = new GsiConfigFile(3515, "tok", () => folders);
            Check(!cfg.IsInstalled && cfg.InstallCount == 2, "config: not installed at first");
            Check(cfg.Install().Count == 2 && cfg.IsInstalled, "config: installed into every CS2 folder");
            Check(cfg.Content.Contains("\"uri\"       \"http://127.0.0.1:3515/gsi\"") && cfg.Content.Contains("\"tok\""), "config: uri and token");
            Check(!new GsiConfigFile(3516, "tok", () => folders).IsInstalled, "config: another port is not 'installed'");
            File.Delete(Path.Combine(folders[1], GsiConfigFile.FileName));
            Check(!cfg.IsInstalled, "config: one install missing → not installed");
            cfg.Uninstall();
            Check(folders.All(f => !File.Exists(Path.Combine(f, GsiConfigFile.FileName))), "config: uninstall removes all");
            Check(!new GsiConfigFile(1, "x", () => Array.Empty<string>()).IsInstalled, "config: no CS2 → not installed");
            Check(SteamLocator.Cs2CfgFolders().All(Directory.Exists), "steam locator returns existing folders only");
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void DemoPlayerCases(IRoundModel m)
    {
        var hub = new GameStateHub(m);
        var demo = new DemoPlayer(hub);
        int changes = 0;
        hub.Changed += _ => Interlocked.Increment(ref changes);
        demo.FeedSteps(6);
        Check(hub.Current.Status == RoundStatus.Live && changes == 6, "demo: FeedSteps", $"{hub.Current.Status} {changes}");
        for (int i = 0; i < 50; i++) { demo.Toggle(); demo.Toggle(); }   // start/stop hammering must not break state
        demo.Start();
        Thread.Sleep(100);
        Check(demo.IsPlaying, "demo: playing after start");
        var stopped = new ManualResetEventSlim();
        demo.Stopped += stopped.Set;
        demo.Stop();
        Check(stopped.Wait(2000) && !demo.IsPlaying, "demo: stop ends playback");
        demo.Start();
        Thread.Sleep(50);
        Check(demo.IsPlaying, "demo: can start again");
        demo.Dispose();
    }

    // ---------- HTTP server ----------
    private static async Task Http(IRoundModel model, Func<JsonObject> live)
    {
        const int Port = 3599;
        var hub = new GameStateHub(model);
        using var server = new OverlayServer(hub, Port, "tok", Encoding.UTF8.GetBytes("<html>overlay</html>"));
        server.Start();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{Port}"), Timeout = TimeSpan.FromSeconds(5) };
        async Task<string> State() => await http.GetStringAsync("/state");
        StringContent Body(JsonNode p) => new(p.ToJsonString(), Encoding.UTF8, "application/json");

        var p = live(); p["auth"]!["token"] = "tok";
        Check((await http.PostAsync("/gsi", Body(p))).IsSuccessStatusCode, "POST /gsi → 200");
        Check((await State()).Contains("\"Live\""), "state is Live right after the POST (no race)");

        var wrong = live(); wrong["auth"]!["token"] = "bad"; wrong["map"]!["name"] = "de_nuke";
        Check((await http.PostAsync("/gsi", Body(wrong))).StatusCode == HttpStatusCode.BadRequest, "wrong token → 400");
        Check(!(await State()).Contains("de_nuke"), "wrong token ignored");
        wrong.Remove("auth");
        await http.PostAsync("/gsi", Body(wrong));
        Check(!(await State()).Contains("de_nuke"), "missing token ignored");

        Check((await http.GetAsync("/nope")).StatusCode == HttpStatusCode.NotFound, "unknown path → 404");
        Check((await http.GetStringAsync("/overlay?lang=tr&size=compact")).Contains("overlay"), "overlay with query string");
        Check((await http.GetStringAsync("/")).Contains("overlay"), "root serves the overlay");

        foreach (var body in new[] { "", "{", "[1,2]", "null", "\"x\"", new string('a', 300000) })
            await http.PostAsync("/gsi", new StringContent(body));
        foreach (var raw in new[] { "GARBAGE\r\n\r\n", "GET\r\n\r\n", "POST /gsi HTTP/1.1\r\nContent-Length: 99999999\r\n\r\n",
                                    "POST /gsi HTTP/1.1\r\nContent-Length: -5\r\n\r\n", "GET / HTTP/1.1\r\n" + new string('X', 70000) })
            await RawRequest(Port, raw);
        using var idle = new TcpClient();
        await idle.ConnectAsync(IPAddress.Loopback, Port);   // connects and never speaks
        Check((await State()).Contains("Live"), "server alive after garbage and idle connections");

        // the bug found on 2026-12-05: an overlay that stops reading froze every GSI post
        using var stuck = new TcpClient { ReceiveBufferSize = 1024 };
        await stuck.ConnectAsync(IPAddress.Loopback, Port);
        await stuck.GetStream().WriteAsync(Encoding.ASCII.GetBytes("GET /events HTTP/1.1\r\nHost: x\r\n\r\n"));
        await Task.Delay(200);
        int accepted = 0;
        var started = DateTime.Now;
        for (int i = 0; i < 600; i++)
        {
            try { if ((await http.PostAsync("/gsi", Body(p))).IsSuccessStatusCode) accepted++; }
            catch (TaskCanceledException) { break; }
        }
        Check(accepted == 600, "a frozen overlay client does not block GSI", $"{accepted}/600 in {(DateTime.Now - started).TotalMilliseconds:F0} ms");

        var events = await ReadEvents(http, count: 3, during: async () =>
        {
            for (int i = 0; i < 3; i++) { await http.PostAsync("/gsi", Body(p)); await Task.Delay(50); }
        });
        Check(events >= 3, "a normal overlay client gets every update", $"{events}");

        var results = await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => http.PostAsync("/gsi", Body(p))));
        Check(results.All(r => r.IsSuccessStatusCode), "64 parallel posts");
        Check((await State()).Contains("\"Live\""), "state consistent after parallel posts");

        hub.ExpireIfSilent(TimeSpan.Zero);
        Check((await State()).Contains("Waiting"), "silence → Waiting");
    }

    private static async Task RawRequest(int port, string request)
    {
        try
        {
            using var c = new TcpClient();
            await c.ConnectAsync(IPAddress.Loopback, port);
            var s = c.GetStream();
            await s.WriteAsync(Encoding.ASCII.GetBytes(request));
            c.Client.Shutdown(SocketShutdown.Send);
            await Task.WhenAny(s.ReadAsync(new byte[256]).AsTask(), Task.Delay(2000));
        }
        catch (Exception e) when (e is IOException or SocketException) { }
    }

    private static async Task<int> ReadEvents(HttpClient http, int count, Func<Task> during)
    {
        int got = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var reader = Task.Run(async () =>
        {
            try
            {
                using var stream = await http.GetStreamAsync("/events", cts.Token);
                using var sr = new StreamReader(stream);
                while (got <= count)   // the first event is the current state, then `count` updates
                {
                    var line = await sr.ReadLineAsync(cts.Token);
                    if (line == null) break;
                    if (line.StartsWith("data: ")) got++;
                }
            }
            catch (OperationCanceledException) { }
        });
        await Task.Delay(300);
        await during();
        await reader;
        return got - 1;
    }
}
