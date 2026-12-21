# Solo Check integration tests

Solo Check runs the compiled mod against the game's Join screen in a temporary Godot scene. It simulates Steam activity and records the player selected by each Join button before a connection starts.

## Run

Use the .NET 10 SDK and the native Linux, Windows or macOS installation of Slay the Spire 2. For a custom Steam library, [set `GameDir`](../../README.md#build-and-test) to the installed game's `data_sts2_*` folder. The first build may need internet access to restore .NET targeting packs. The simulation runs offline without a Steam session.

From the repository root, run

```sh
dotnet run --project tests/Integration -c Release
```

After `SOLO PASS`, open `tests/Integration/Results.html` in a browser. Select a scenario to compare the simulated roster with the measured button order and lobby boxes. A failed run preserves the last successful report.

## Review order

The default suite runs **892 checks** across 40 scenarios, including 254 Join button selections. Before the scenarios, Solo Check verifies the DLL and manifest versions, the Join screen patch and attachment with a missing or non-label `TitleLabel`.

All scenarios run automatically in the order listed in [Scenarios.txt](Scenarios.txt). The report groups them by review priority.

| Priority | Scenarios | Coverage |
| --- | --- | --- |
| P1 · Core behavior | 01–09 | Shared and single-friend boxes, lobby changes, filtering, scrolling and recovery after an empty list. |
| P2 · Edge cases | 10–22 | 16 friends in one lobby or 16 separate lobbies, uneven groups and missing IDs, including a lone friend losing their ID. |
| P3 · Mixed rosters | 23–40 | 18 fixed combinations of shared lobbies, single-friend lobbies and unavailable activity. |

## Try a different roster

Each row in [Scenarios.txt](Scenarios.txt) refreshes the same Join screen. A friend's position determines their name across refreshes. Each distinct lobby number gets one box, even when it appears just once.

```text
Same room | 10 20 10
Alex switches rooms | 20 20 10
```

On the first refresh, Alex and Casey share a box and Bo has a box labeled `1 friend`. On the second, Alex and Bo share a box and Casey gets the `1 friend` box. Keep related rows together to test changes between refreshes.

| Entry | Simulated Steam response |
| --- | --- |
| `1`–`99999` | A valid lobby with that test number |
| `off` | No game activity |
| `other` | Playing another game |
| `hidden` | The game sees lobby ID `0` and omits the friend from the list |
| `lost` | The game lists the friend, then the mod sees lobby ID `0` and leaves the button unboxed |

Use a title of 1–72 characters and 1–16 entries per row. An optional heading such as `# [P1 · Core behavior]` groups the following rows in the report. Blank lines and other `#` comments are ignored.

Append a row and rerun the command to try a new scenario. Invalid entries are reported with their line number. Custom rosters change the check and button totals.

## How it works

- `dotnet run` builds [Solo Check](SoloCheck.csproj) and [the mod](../../src/FriendsByLobby.csproj) together. A failed build stops the run.
- [Program.cs](Program.cs) starts a copy of the installed game engine in a temporary directory with an empty scene and a separate home folder. It excludes installed mods, saves and the native Steam library.
- [Probe.cs](Probe.cs) supplies simulated Steam responses, checks the buttons and captions in each lobby box, verifies scrolling and triggers each Join button.

The report shows a diagram of the measured layout. Live Steam visibility, multiplayer connections and game artwork require in-game verification. Solo Check calls private game methods that may change between releases.
