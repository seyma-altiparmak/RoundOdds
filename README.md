# RoundOdds

**Live round win probability for Counter-Strike 2, as an OBS overlay.**

RoundOdds is a small Windows app. It reads the match state through CS2's official
[Game State Integration](https://developer.valvesoftware.com/wiki/Counter-Strike:_Global_Offensive_Game_State_Integration)
(GSI), feeds every moment of the round to a logistic regression model trained on 88,000 tournament snapshots,
and serves a CT/T probability bar that you add to OBS as a browser source. The bar moves as players die, the
bomb goes down and the clock runs out.

![overlay states](docs/overlay.png)

![the app window](docs/window.png)

---

## Contents

- [Features](#features)
- [Quick start](#quick-start)
- [Setup in detail](#setup-in-detail)
    - [1. Connect CS2](#1-connect-cs2)
    - [2. Watch a match as a spectator](#2-watch-a-match-as-a-spectator)
    - [3. Add the overlay to OBS](#3-add-the-overlay-to-obs)
- [What the overlay shows](#what-the-overlay-shows)
- [The window](#the-window)
- [How it works](#how-it-works)
- [The model](#the-model)
- [Local HTTP API](#local-http-api)
- [Files and settings](#files-and-settings)
- [Privacy and security](#privacy-and-security)
- [Troubleshooting](#troubleshooting)
- [Code layout](#code-layout)
- [Building](#building)
- [Tests](#tests)
- [Credits](#credits)

---

## Features

- **Live win probability** for both sides, updated up to four times a second.
- **OBS overlay** as a browser source: transparent background, normal or compact size, Turkish or English.
- **One-click CS2 setup**: finds CS2 in every Steam library and writes the GSI config for you.
- **Demo mode**: three real rounds from the dataset, so you can set up OBS without starting CS2.
- **Round recap**: when a round ends the overlay shows the winner and the model's last call.
- **Local only**: everything runs on your PC, nothing is sent anywhere.
- **Single file**: one `RoundOdds.exe`, no installer and no .NET needed. Runs in the tray while you stream.

## Quick start

1. Download `RoundOdds.exe` and run it (Windows 10 or 11).
2. Click **Connect to CS2**, then (re)start CS2.
3. Watch a match as a spectator: GOTV, a demo, or the in-game Watch tab.
4. In OBS: **Add source → Browser**, URL `http://127.0.0.1:3515/overlay`, width **600**, height **90**.

To try it without CS2, click **Play demo** and look at the OBS source.

## Setup in detail

### 1. Connect CS2

**Connect to CS2** writes this file into every CS2 install it finds:

```
<Steam library>\steamapps\common\Counter-Strike Global Offensive\game\csgo\cfg\gamestate_integration_roundodds.cfg
```

To find CS2, the app reads Steam's install path from the registry and the library list in
`steamapps\libraryfolders.vdf`. CS2 still uses the old CS:GO folder name. The file tells CS2 to post the game
state to the app:

```
"RoundOdds"
{
    "uri"       "http://127.0.0.1:3515/gsi"
    "timeout"   "1.1"
    "buffer"    "0.1"
    "throttle"  "0.25"
    "heartbeat" "10.0"
    "auth"      { "token" "<random token from your settings>" }
    "data"
    {
        "provider" "1"  "map" "1"  "round" "1"  "phase_countdowns" "1"  "bomb" "1"
        "allplayers_id" "1"  "allplayers_state" "1"  "allplayers_weapons" "1"
    }
}
```

CS2 reads GSI files only at start-up, so restart it after connecting. **Remove** deletes the file again.

To check that it works, open CS2. Within a few seconds the window's status changes from *Waiting for CS2* to
*Not in a match*.

### 2. Watch a match as a spectator

The model needs both teams' health, money and weapons. **CS2 sends that only to spectators.** While you play,
it sends no data about the enemy team (otherwise it would be a wallhack). In that case the window shows
*No spectator data* and the overlay stays hidden.

Ways to watch as a spectator:

| Way | How |
|---|---|
| A downloaded demo | Put the `.dem` file in `game\csgo\` and type `playdemo <name>` in the console. `Shift+F2` opens the demo controls, so you can jump around and change speed. |
| GOTV | Connect to a match's GOTV server. |
| Watch tab | Open a match from CS2's **Watch** tab. |

This is why RoundOdds suits **watch parties, tournament co-streams, casters and demo reviews** best.

### 3. Add the overlay to OBS

1. **Sources → + → Browser**.
2. URL: the address shown in the app (default `http://127.0.0.1:3515/overlay`).
3. Width **600**, height **90** (compact: 380 × 70). Leave *Custom CSS* empty or use the tip below.
4. The page background is transparent. Place the bar wherever you like.

The options in the app build the URL for you. You can also add them by hand:

| Parameter | Values | Effect |
|---|---|---|
| `lang` | `tr`, `en` | Overlay language. Without it, the browser's language decides. |
| `size` | `compact` | Smaller bar (360 px wide). |
| `buy` | `hide` | Hide the overlay during buy time instead of showing a grey 50/50 bar. |
| `theme` | `dark`, `neon`, `team`, `light` | Ready-made colour theme. Without it, the default look. |
| `preview` | JSON or empty | Static preview without the app's data, e.g. `?preview` (used for screenshots). |

Example: `http://127.0.0.1:3515/overlay?lang=tr&size=compact&buy=hide&theme=neon`

**Custom colours.** The page uses CSS variables. You can override them in OBS's *Custom CSS* box. This works with
every theme: your values win over the theme's.

```css
:root { --ct: #4aa3ff; --t: #ffb02e; --bg: rgba(0, 0, 0, 0.7); --fg: #ffffff; --dim: #b0b0b0; }
```

The bar's empty track and the grey buy-time bar use `--track` and `--neutral`.

## What the overlay shows

| Moment | Overlay |
|---|---|
| Live round | CT % and T % with the bar, alive count (e.g. `4v3`), score. *Bomb planted* after the plant. |
| Buy time | Grey 50/50 bar with *Buy time* (or hidden with `buy=hide`). The model was not trained on buy time. |
| Round over | The winner and the model's last call, e.g. *T won · model said T 92%*. |
| Map not in the training data | Prediction as usual, plus *map not in training data*. |
| CS2 closed, menu, warmup, playing yourself | Hidden, so your viewers never see an error. |

## The window

- **Live card**: status dot and status, the same bar as the overlay, and a line with map, score, alive count,
  time left and bomb.
- **1 Connect CS2**: writes or removes the GSI file and shows whether it is in place.
- **2 Add to OBS**: the overlay URL with **Copy** and **Preview**, plus the *Compact*, *Hide during buy time*,
  language and *Theme* (Default, Dark, Neon, Team colours, Light) options.
- **Play demo / Stop demo**: replays three test-set rounds (each with a bomb plant and a big swing) through the
  same pipeline as real CS2 data.
- **Türkçe / English** (top right): switches the window language and restarts the app.

Closing the window hides it to the tray, so the overlay keeps working while you stream. Double-click the
tray icon to open the window again. Right-click → **Exit** quits.

## How it works

```
 CS2 (spectating)
   │  POST /gsi, JSON, every ≥ 0.25 s, plus a heartbeat every 10 s
   ▼
 OverlayServer ── token check ──▶ GameStateHub ──▶ RoundTracker
                                                      │  TeamAggregator: allplayers → team totals
                                                      │  BombClock: bomb timer across phases
                                                      │  FeatureBuilder: totals → 83 model inputs
                                                      ▼
                                                   IRoundModel (logistic regression) → p(T wins)
                                                      │
                     RoundSnapshot ◀──────────────────┘
                          │
          ┌───────────────┴────────────────┐
          ▼                                ▼
  window (LiveCard)        EventBroadcaster → GET /events (server-sent events)
                                           → overlay.html in OBS
```

1. **Input.** CS2 posts its state to `127.0.0.1:3515/gsi`. A post without the right `auth.token` is
   rejected.
2. **Round state.**
    - The payload's phase decides the status: menu, warmup, buy time, live or round over.
    - Freeze time starts a new round.
    - Without an `allplayers` block the status is *no spectator data*.
3. **Team totals.** The tracker builds the same totals as the training data, per team:
    - health, armor and money
    - helmets, defuse kits and players alive
    - one count per weapon carried, grenades by how many are held
4. **Time left.** This is the round timer (1:55 down to 0). After the plant it becomes the **bomb timer**
   (40 s), as in the dataset. During a defuse CS2 shows the defuse timer instead, so the app keeps its own
   bomb clock from the moment of the plant.
5. **Features.** The totals become the 83 model inputs, exactly like the MATLAB preprocessing.
6. **Output.** The snapshot goes to the window and to every open overlay page.
    - Each overlay connection has its own small queue.
    - A page that stops reading (hidden OBS source, sleeping tab) is dropped and reconnects by itself, so it
      cannot hold up anything else.
    - After 20 s without data the status returns to *Waiting for CS2*.

## The model

RoundOdds uses the model from a numerical optimization course project (CENG515 *Numerical Methods in
Optimization*, Pamukkale University).

### Data

[CS:GO Round Winner Classification](https://www.openml.org/d/43430) (OpenML 43430, CC0): 122,410 snapshots
from high-level tournament matches of 2019–2020. One snapshot was taken about every 20 s of a round, with 97
columns per snapshot.

### Cleaning

- **Label shift.** In this dataset, the first snapshot of a round (buy time) carries the *previous* round's
  winner (99.2% of checked cases). The other buy-time snapshots are inconsistent too. All buy-time snapshots
  (time left > 115 s) were removed: **88,695 snapshots in 20,774 rounds**, of which 14 rounds still have
  mixed labels.
- **Round numbers.** The dataset has none. They were rebuilt from score changes, map changes and the clock
  jumping back up.
- **Sparse columns.** 19 weapon columns that are non-zero in fewer than 0.1% of the rows were dropped
  (7 were always zero).

### Inputs (83)

| Group | Inputs |
|---|---|
| Team pairs | CT − T difference and CT + T sum of health, armor, money and players alive (8) |
| Equipment | helmets, defuse kits, weapon counts per team, grenade counts per team |
| Round | time left (bomb timer after the plant), CT score, T score, bomb planted |
| Map | one-hot for cache, dust2, mirage, nuke, overpass, train and vertigo. Inferno is the reference. |

The CT/T pairs are stored as difference and sum because adding the difference next to the raw columns
would make them linearly dependent, which makes Newton's Hessian singular. Inputs are standardized with
the training mean and standard deviation.

### Training

- **Split.** By round, 60/20/20. Moments of the same round never appear in both training and test.

  | Set | Moments | Rounds | Share of T wins |
  |---|---:|---:|---:|
  | Training | 53,033 | 12,464 | 51.7% |
  | Validation | 17,851 | 4,155 | 51.1% |
  | Test | 17,811 | 4,155 | 53.3% |

- **Logistic regression** (cross-entropy). Four methods were run with a golden-section line search, from
  x₀ = 0 until ‖∇F‖ < 1e-5:

  | Method | Iterations | Time (s) | Final F |
  |---|---:|---:|---:|
  | Newton | 4 | 0.3 | 0.472004 |
  | BFGS | 73 | 3.8 | 0.472004 |
  | Conjugate gradient | 120 | 6.0 | 0.472004 |
  | Steepest descent | 3,000 (limit) | 148 | 0.472022 |

  The Hessian's condition number at the optimum is about 8,560, which explains steepest descent's slow
  zig-zag. Its measured rate (0.99952) matches the theory (0.99953). **The app uses the Newton solution.**

- **MISO neural network** (one hidden layer, trained with Levenberg–Marquardt). It was compared with 5-fold
  cross-validation over the rounds. The simplest network (1 hidden neuron) won and reached the same test
  accuracy (75.3%). The logistic model was kept as the simpler one.

### Results on the test set (17,811 moments)

| | Value |
|---|---:|
| Accuracy | **75.3%** |
| Precision (T) | 78.6% |
| Recall (T) | 73.6% |
| F1 | 0.760 |
| Cross-entropy | 0.468 |

Accuracy depends on how much of the round is left:

| Time left | 100–115 s | 80–100 s | 60–80 s | 40–60 s | 20–40 s | 0–20 s |
|---|---:|---:|---:|---:|---:|---:|
| Accuracy | 65.4% | 69.2% | 75.0% | 76.7% | 84.4% | 89.9% |

After the bomb is planted the accuracy is **91.2%** (2,748 moments). Without a plant it is 72.4%.

### Is 75% the ceiling?

Probably, for a single snapshot. Stronger models were checked on the *same* round-based split with
scikit-learn:

| Model | Round-based split | Row-based split |
|---|---:|---:|
| Logistic regression | 75.3% | 74.7% |
| Gradient boosting | 74.7% | 79.3% |
| Random forest | 74.7% | **86.0%** |

The 85%+ figures you can find online come from row-based splits. With a row-based split, moments of the same
round land in both training and test, so the model memorizes rounds. Split by round, all models end up near
75%.

### What moves the prediction

The largest standardized weights:

- **Fewer players alive on CT's side compared to T's** pushes the bar to T, and so does **lower CT health**
  compared to T's.
- **T rifles** (AK-47, SG 553) and **bomb planted** push it to T.
- **CT weapons** (M4A4, USP-S, AWP, Desert Eagle) push it to CT, and so does T being on Glocks (an eco round).

The scenario tests check this direction: removing one T player always lowers p(T), and removing a CT player
always raises it.

### Limits

- The data is **CS:GO 2019–2020**. CS2's economy, weapons and MR12 format are close, but expect a little less
  than 75% in live CS2 matches.
- **Ancient and Anubis** were not in the data. They are encoded like the reference map, and the overlay
  says so.
- **No prediction during buy time**, because the model was not trained on it.
- One snapshot at a time: the model does not know the round's history (who won the last rounds, timeouts and
  so on).

## Local HTTP API

The server listens on `127.0.0.1` only (default port 3515):

| Method | Path | Purpose |
|---|---|---|
| `POST` | `/gsi` | CS2 Game State Integration input. `200 ok`, or `400` if the token is wrong. |
| `GET` | `/` or `/overlay` | The overlay page. |
| `GET` | `/events` | Server-sent events: the current snapshot at once, then one message per change, and a `: ping` comment after 15 s of silence. |
| `GET` | `/state` | The current snapshot. |

Snapshot JSON (`/state` and every `/events` message):

```jsonc
{
  "status": "Live",            // Waiting | NotInMatch | NoObserverData | BuyTime | Live | RoundOver
  "pT": 0.778,                 // p(T wins), null when not live
  "pCT": 0.222,
  "lastPT": 0.778,             // last live prediction of this round (kept at round over)
  "map": "de_dust2",
  "mapKnown": true,            // false if the map was not in the training data
  "ctScore": 1, "tScore": 5,
  "ctAlive": 3, "tAlive": 3,
  "timeLeft": 28.1,            // round timer, or bomb timer after the plant
  "bomb": true,
  "winner": null               // "CT" / "T" at round over
}
```

You can build your own overlay or bot on top of `/events` or `/state`.

## Files and settings

| What | Where |
|---|---|
| App | `RoundOdds.exe`, anywhere. |
| Settings | `%APPDATA%\RoundOdds\settings.json` |
| GSI file | `...\Counter-Strike Global Offensive\game\csgo\cfg\gamestate_integration_roundodds.cfg` |

The settings file:

| Field | Default | Meaning |
|---|---|---|
| `Port` | 3515 | HTTP port. After changing it, click **Connect to CS2** again and update the OBS URL. |
| `Token` | random | Shared secret written into the GSI file. Created on first start. |
| `Compact`, `HideBuyTime`, `OverlayLang` | false, false, "" | Overlay options from the window. |
| `UiLang` | "" | Window language: `tr`, `en`, or empty to follow Windows. |

The environment variable `ROUNDODDS_LANG=tr|en` overrides the window language.

**Uninstall:**

1. Click **Remove**, which deletes the GSI file.
2. Quit from the tray.
3. Delete `RoundOdds.exe` and `%APPDATA%\RoundOdds`.

## Privacy and security

- The server binds to **127.0.0.1**. It cannot be reached from other computers and needs no firewall rule
  or admin rights.
- Game data stays in memory. Nothing is logged, uploaded or collected.
- CS2's posts must carry the random token from the GSI file. Other local programs cannot inject fake game
  states.
- GSI is Valve's official interface for overlays and tools. RoundOdds does not touch the game's memory or
  files, apart from the one `.cfg` it writes.

## Troubleshooting

| Problem | Fix |
|---|---|
| *Waiting for CS2* although CS2 is open | Restart CS2 after **Connect to CS2**. Check that the window says *Connected*. If the port was changed, connect again. |
| *No spectator data* | You are playing, not spectating. Open a demo, GOTV or the Watch tab. |
| Overlay is empty in OBS | That is expected outside live spectating. Click **Play demo** to test, and check the URL and port. |
| *No CS2 install found* | CS2 must be installed through Steam. Libraries in `libraryfolders.vdf` are searched. |
| *Port 3515 is used by another program* | Set another `Port` in `settings.json`, then connect again and update the OBS URL. |
| *RoundOdds is already running* | It is in the tray. Double-click the icon. |
| Windows SmartScreen warning | The exe is not code-signed. Click **More info → Run anyway**. |
| The bar seems stuck at 50/50 grey | That is buy time. The model starts when the round goes live. |

## Code layout

```
src/RoundOdds/
  Program.cs              composition root: settings, single instance, server, window
  Core/                   no UI code; compiled straight into the tests
    Prediction/
      IRoundModel.cs      the model contract: features in, p(T wins) out
      LogisticModel.cs    loads Assets/model.json (weights, mean, std)
      FeatureBuilder.cs   dataset columns → model inputs (mirrors veri_hazirla.m)
    Gsi/
      RoundTracker.cs     one payload → RoundSnapshot; round phases, bomb timer, last prediction
      TeamAggregator.cs   allplayers → team totals in the dataset's column names
      BombClock.cs        bomb timer that survives the defuse phase
      ItemNames.cs        CS2 item names ↔ dataset names (weapon_m4a1_silencer ↔ m4a1s)
      JsonRead.cs         forgiving JSON reads: missing/wrong types → null, NaN rejected
      RoundSnapshot.cs    what the UI and the overlay show
    Server/
      OverlayServer.cs    routes: /gsi, /overlay, /events, /state
      MiniHttpServer.cs   TcpListener-based HTTP/1.1, 127.0.0.1 only, request timeouts and size limits
      HttpMessage.cs      request parsing and responses
      EventBroadcaster.cs server-sent events with one bounded queue per client
      GameStateHub.cs     thread-safe current state; ordered change events
      SnapshotJson.cs     the overlay's JSON shape
    Cs2/
      GsiConfigFile.cs    the .cfg: content, install, check, remove
      SteamLocator.cs     Steam libraries → CS2 cfg folders
  App/                    settings, demo player, overlay URL, embedded resources
  Ui/                     MainForm, LiveCard, Cs2Card, ObsCard, ProbBar, Theme, Loc (TR/EN), WindowRenderer
  Assets/                 model.json, overlay.html, demo.json, app.ico
tests/RoundOdds.Tests/    parity and scenario tests (console app)
tools/                    export_model.m, end-to-end scripts, Turkish guide source
docs/                     screenshots
```

**Extending it**

- **Another model** (for example the project's MISO neural network): implement `IRoundModel` and pass it to
  `GameStateHub` in `Program.cs`. The GSI, server and UI code stay the same.
- **Another output** (a Twitch extension backend, a chat bot): subscribe to `GameStateHub.Changed`, or read
  `GET /events` from outside the app.
- **Another language**: add the strings in `Ui/Loc.cs` and in the `L` table of `overlay.html`.

## Building

You need the .NET 8 SDK on Windows.

```bat
dotnet build src/RoundOdds -c Release

dotnet publish src/RoundOdds -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
```

`dist\RoundOdds.exe` is about 72 MB because it contains the .NET runtime. Attach it to a GitHub release
rather than committing it.

## Tests

```bat
dotnet run --project tests/RoundOdds.Tests -c Release -- parity <csgo_round_snapshots.csv> tests/parity.csv src/RoundOdds/Assets/demo.json
dotnet run --project tests/RoundOdds.Tests -c Release -- scenarios src/RoundOdds/Assets/demo.json
```

**parity** checks the C# model against MATLAB on all 17,811 test-set moments, and also rebuilds
`demo.json`. It runs twice:

- straight from the dataset columns
- after turning each moment into a synthetic CS2 GSI payload (5 + 5 players carrying the same team totals) and
  reading it back

The largest difference to MATLAB's probability is **7e-16** both times.

**scenarios** runs 95 checks:

- **A full round:** freeze, live, plant, defuse (the bomb clock keeps running), round over (the last
  prediction is kept), next round.
- **Modes and maps:** spectator vs player mode, warmup, halftime, game over, maps outside the data.
- **Odd payloads:** NaN, infinities, numbers as strings, wrong types, missing blocks, 11 players. Also
  20,000 randomly mutated payloads, none of which may crash the app.
- **Model direction:** a T death lowers p(T), a CT death raises it.
- **HTTP server:**
    - wrong and missing token, garbage requests, oversized and negative `Content-Length`
    - idle connections
    - an overlay client that stops reading (this must not block CS2's input)
    - 64 parallel posts
- **Other parts:** settings (broken and invalid files), the GSI file (install into several folders, check,
  remove), demo start/stop.

**Other tools**

- `tools/e2e_demo.ps1` and `tools/e2e_lang.ps1` drive the packaged exe through UI Automation (no mouse, no
  focus change).
- `RoundOdds.exe --render out.png [steps]` draws the window to a PNG off screen after the first demo steps.
- `tools/export_model.m` re-exports `model.json` and `tests/parity.csv` from the MATLAB project.

## Credits

- Dataset: *CS:GO Round Winner Classification*, OpenML 43430 (CC0), from Skybox's CS:GO AI challenge.
- Model and analysis: CENG515 course project, Pamukkale University.
- RoundOdds is not affiliated with or endorsed by Valve Corporation. Counter-Strike and CS2 are trademarks of
  Valve Corporation.

## License

MIT, see [LICENSE](LICENSE).

For entertainment and broadcast use only. Not betting advice.
