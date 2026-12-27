using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Platform.Steam;
using MegaCrit.Sts2.Core.Saves;
using Steamworks;

// Exercise the game's Join screen in a headless scene with simulated Steam activity.
internal static class Probe
{
    private const int ListHeight = 660;
    private static readonly string[] Names =
        ["Alex", "Bo", "Casey", "Drew", "Ellis", "Finn", "Gray", "Hana",
         "Ira", "Jules", "Kai", "Lane", "Mika", "Noa", "Ori", "Paz"];
    private static readonly ulong[] PlayerIds = Enumerable.Range(0, Names.Length)
        .Select(i => new CSteamID(new AccountID_t((uint)(10000 + i)),
            EUniverse.k_EUniversePublic, EAccountType.k_EAccountTypeIndividual).m_SteamID)
        .ToArray();
    private static string[] rooms = [];
    private static int[] reads = [];
    private static readonly List<int> created = [];
    private static ulong selected;
    private static int connections;
    private static int checks;
    private static int enumerations;

    private static CSteamID Lobby(uint id) => new(new AccountID_t(id), 0x40000,
        EUniverse.k_EUniversePublic, EAccountType.k_EAccountTypeChat);

    private static void SetRoster(params string[] roster)
    {
        rooms = roster;
        reads = new int[rooms.Length];
        created.Clear();
        enumerations = 0;
    }

    private static int Index(ulong id)
    {
        int i = Array.IndexOf(PlayerIds, id, 0, rooms.Length);
        return i >= 0 ? i : throw new InvalidOperationException("Unexpected player outside the simulated roster.");
    }

    // Both the game and the mod read from the same simulated roster.
    private static bool Count(ref int __result)
    {
        enumerations++;
        __result = rooms.Length;
        return false;
    }

    private static bool At(int __0, ref CSteamID __result)
    {
        __result = new CSteamID(PlayerIds[__0]);
        return false;
    }

    private static bool GamePlayed(CSteamID __0, ref FriendGameInfo_t __1, ref bool __result)
    {
        int i = Index(__0.m_SteamID);
        int read = ++reads[i];
        string value = rooms[i];
        __result = value != "off";
        __1 = default;
        if (__result)
        {
            __1.m_gameID = new CGameID(value == "other" ? 646570UL : 2868840UL);
            __1.m_steamIDLobby = value switch
            {
                "hidden" => default,
                "lost" => read == 1 ? Lobby(100001) : default,
                "error" => read == 1 ? Lobby(100001) : throw new InvalidOperationException("Simulated lookup failure."),
                "other" => Lobby(100002),
                _ => Lobby(uint.Parse(value))
            };
        }
        return false;
    }

    private static bool Online(ref bool __result) { __result = true; return false; }
    private static bool Connected(ref CancellationToken __result) { __result = default; return false; }
    private static bool NoSceneAssets() => false;

    // Construct game buttons without loading avatars or scene assets.
    private static bool Button(ulong __0, ref NJoinFriendButton __result)
    {
        int i = Index(__0);
        created.Add(i);
        var button = new NJoinFriendButton
        {
            Name = Names[i], FocusMode = Control.FocusModeEnum.All,
            CustomMinimumSize = new Vector2(384, 100)
        };
        AccessTools.Property(typeof(NJoinFriendButton), "PlayerId").SetValue(button, __0);
        __result = button;
        return false;
    }

    // Capture the game's selected player before a network connection starts.
    private static bool RecordTarget(IClientConnectionInitializer __0, ref Task __result)
    {
        selected = (ulong)AccessTools.Field(typeof(SteamClientConnectionInitializer),
            "_playerSteamId").GetValue(__0)!;
        connections++;
        __result = Task.CompletedTask;
        return false;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++;
    }

    // Give queued deletions, deferred reparenting and container layout time to finish.
    private static async Task Settle(SceneTree tree)
    {
        for (int i = 0; i < 4; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }

    private static (NJoinFriendScreen, NJoinFriendScreenButtonLayout) SetUp(SceneTree tree, Control? title)
    {
        var screen = new NJoinFriendScreen { Name = "JoinScreen", Size = new Vector2(1920, 1080) };
        foreach (var name in new[] { "_loadingFriendsIndicator", "_noFriendsLabel" })
        {
            var field = AccessTools.Field(typeof(NJoinFriendScreen), name);
            var node = (Control)Activator.CreateInstance(field.FieldType)!;
            node.Name = name == "_noFriendsLabel" ? "NoFriendsText" : "LoadingIndicator";
            node.MouseFilter = Control.MouseFilterEnum.Ignore;
            node.Visible = false;
            screen.AddChild(node);
            node.Owner = screen;
            node.UniqueNameInOwner = true;
            field.SetValue(screen, node);
        }
        if (title != null)
        {
            title.Name = "TitleLabel";
            screen.AddChild(title);
        }
        var frame = new MarginContainer { Name = "ListMargin", Size = new Vector2(813, ListHeight) };
        screen.AddChild(frame);
        var list = new NJoinFriendScreenButtonLayout { Name = "ButtonContainer" };
        frame.AddChild(list);
        list.Owner = screen;
        list.UniqueNameInOwner = true;
        AccessTools.Field(typeof(NJoinFriendScreen), "_buttonContainer").SetValue(screen, list);
        tree.Root.AddChild(screen);
        return (screen, list);
    }

    // The title provides a font when present. Attachment must also work without it.
    private static async Task CheckTitleCompatibility(SceneTree tree, Control? title)
    {
        string variant = title == null ? "missing" : "a plain Control";
        var (screen, list) = SetUp(tree, title);
        await Settle(tree);
        Check(list.GetMeta("friends_by_lobby_attached", false).AsBool(),
            $"The mod did not attach when TitleLabel was {variant}.");
        GD.Print($"PASS  Compatibility   ·   Mod attached when TitleLabel was {variant}");
        screen.QueueFree();
        await Settle(tree);
    }

    // Never patch a base class if a game update removes an override.
    private static MethodInfo RequiredMethod(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    private static void InstallPatches(Assembly mod)
    {
        var sandbox = new Harmony("local.friendsbylobby.solo.stubs");
        void Stub(Type target, string method, string handler)
        {
            var entry = RequiredMethod(target, method);
            sandbox.Patch(entry, prefix: new HarmonyMethod(typeof(Probe), handler));
        }
        Stub(typeof(SteamFriends), "GetFriendCount", nameof(Count));
        Stub(typeof(SteamFriends), "GetFriendByIndex", nameof(At));
        Stub(typeof(SteamFriends), "GetFriendGamePlayed", nameof(GamePlayed));
        Stub(typeof(SteamUser), "BLoggedOn", nameof(Online));
        Stub(typeof(SteamInitializer), "get_Initialized", nameof(Online));
        Stub(typeof(SteamInitializer), "get_DisconnectToken", nameof(Connected));
        Stub(typeof(NJoinFriendButton), "Create", nameof(Button));
        Stub(typeof(NJoinFriendButton), "_Ready", nameof(NoSceneAssets));
        Stub(typeof(NJoinFriendScreen), "_Ready", nameof(NoSceneAssets));
        Stub(typeof(NJoinFriendScreen), "JoinGameAsync", nameof(RecordTarget));
        Stub(typeof(MegaCrit.Sts2.addons.mega_text.MegaLabel), "_Ready", nameof(NoSceneAssets));
        new Harmony("local.friendsbylobby.solo.mod").PatchAll(mod);
        var ready = RequiredMethod(typeof(NJoinFriendScreen), "_Ready");
        Check(Harmony.GetPatchInfo(ready).Postfixes.Any(p => p.PatchMethod.DeclaringType?.Assembly == mod),
            "The mod did not attach to this version of the Join screen.");
    }

    private static IEnumerable<(string Title, string Group, string[] Rooms)> ReadScenarios(string path)
    {
        string group = "";
        foreach (var (index, raw) in File.ReadLines(path).Index())
        {
            string line = raw.Trim();
            if (line.StartsWith("# [", StringComparison.Ordinal) && line.EndsWith(']'))
                group = line[3..^1].Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            string location = $"Scenarios.txt line {index + 1}";
            var parts = line.Split('|', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || parts[0].Length is < 1 or > 72)
                throw new FormatException($"{location} needs a short title, a | and the entries.");
            var entries = parts[1].ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (entries.Length < 1 || entries.Length > Names.Length)
                throw new FormatException($"{location} needs 1 to {Names.Length} entries.");
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] is "off" or "other" or "hidden" or "lost") continue;
                if (!uint.TryParse(entries[i], out uint room) || room is < 1 or > 99999)
                    throw new FormatException($"{location} has an invalid room. Use 1–99999, off, other, hidden or lost.");
                entries[i] = room.ToString();
            }
            yield return (parts[0], group, entries);
        }
    }

    private static int[][] CheckRoster(int[] actual)
    {
        var indices = Enumerable.Range(0, rooms.Length);
        var visible = indices.Where(i => rooms[i] is not ("off" or "other" or "hidden")).ToArray();
        var expected = visible.Where(i => rooms[i] != "lost")
            .GroupBy(i => rooms[i]).Select(g => g.ToArray()).ToArray();
        var order = expected.SelectMany(g => g).Concat(visible.Where(i => rooms[i] == "lost"));

        Check(enumerations == 1, "The game did not enumerate the simulated friends exactly once.");
        Check(created.SequenceEqual(visible), "The game's Join list filter changed.");
        Check(indices.All(i => reads[i] == (visible.Contains(i) ? 2 : 1)),
            "Unexpected number of game or mod Steam reads. Received " + string.Join(",", reads));
        Check(actual.SequenceEqual(order), "The displayed friend order differs from the expected result.");
        return expected;
    }

    private static Label[] CaptionsLeftToRight(Panel box) =>
        box.GetChildren().OfType<Label>().OrderBy(label => label.Position.X).ToArray();

    private static int[] CheckLayout(Panel[] boxes, NJoinFriendButton[] buttons, int[] actual, bool scrolling)
    {
        var expected = CheckRoster(actual);
        Check(boxes.Length == expected.Length, "Incorrect number of lobby boxes.");
        Check(boxes.All(box => box.IsVisibleInTree()), "One or more lobby outlines are hidden.");
        var memberships = new int[buttons.Length];
        if (boxes.Length == 0) return memberships;

        var rows = buttons.Select(button => button.GetGlobalRect()).ToArray();
        Check(rows.Zip(rows.Skip(1)).All(pair => pair.First.End.Y <= pair.Second.Position.Y + 0.5f),
            "The grouped buttons did not stay in one vertical list.");
        Check(scrolling == (rows.Sum(row => row.Size.Y) > ListHeight),
            "The scrollbar visibility does not match the height of the list.");
        for (int k = 0; k < boxes.Length; k++)
        {
            var bounds = boxes[k].GetGlobalRect();
            var contained = Enumerable.Range(0, rows.Length).Where(i => bounds.Encloses(rows[i].Grow(-4))).ToArray();
            Check(contained.Select(i => actual[i]).SequenceEqual(expected[k]),
                $"Lobby {k + 1} surrounds the wrong player buttons.");
            var captions = CaptionsLeftToRight(boxes[k])
                .Where(label => label.IsVisibleInTree()).Select(label => label.Text);
            string count = contained.Length == 1 ? "1 friend" : $"{contained.Length} friends";
            Check(captions.SequenceEqual([$"Lobby {k + 1}", count]), $"Missing or incorrect captions for lobby {k + 1}.");
            foreach (int i in contained) memberships[i] = k + 1;
        }
        return memberships;
    }

    private static void CheckCaptions(Panel[] boxes, string language)
    {
        Check(CaptionCases.ByLanguage.TryGetValue(language, out var expected),
            $"Missing expected captions for game language {language}.");
        for (int i = 0; i < boxes.Length; i++)
        {
            var labels = CaptionsLeftToRight(boxes[i]);
            string friends = i == 0 ? expected.Two : expected.One;
            Check(labels.Length == 2 && labels[0].Text == $"{expected.Lobby} {i + 1}" && labels[1].Text == friends,
                $"Wrong {language} captions for lobby {i + 1}. Saw {string.Join(", ", labels.Select(l => l.Text))}.");
            Check(labels.All(label => label.IsVisibleInTree() &&
                label.Text.All(c => char.IsWhiteSpace(c) || label.GetThemeFont("font").HasChar(c))),
                $"Hidden captions or missing glyphs for {language} in lobby {i + 1}.");
        }
    }

    private static async Task CheckLanguages(SceneTree tree, string dir)
    {
        string pack = OS.GetEnvironment("SOLO_GAME_PACK");
        if (!File.Exists(pack))
        {
            GD.Print("SKIP  Language checks require a separate game resource pack.");
            return;
        }
        // Read the installed translations and fonts while keeping the empty test scene and isolated saves.
        Check(ProjectSettings.LoadResourcePack(pack, replaceFiles: false), "Could not load the game's resource pack.");
        var saves = new SaveManager(new GodotFileIo(dir), false);
        SaveManager.MockInstanceForTesting(saves);
        saves.InitSettingsDataForTest();
        // The title already uses a locale-specific font when the screen opens in Korean.
        saves.SettingsSave.Language = "kor";
        LocManager.Initialize();
        var title = new Label();
        title.AddThemeFontOverride("font", FontManager.GetSubstituteFont("kor", FontType.Regular));
        var (screen, list) = SetUp(tree, title);
        await Settle(tree);
        // Only the first lobby has two friends. The rest force scrolling and double-digit labels.
        SetRoster("2", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12", "13", "14", "15");
        var show = RequiredMethod(typeof(NJoinFriendScreen), "ShowFriends").CreateDelegate<Func<Task>>(screen);
        await show();
        await Settle(tree);
        var first = list.GetChildren().OfType<NJoinFriendButton>().First();
        first.GrabFocus();
        var boxes = list.GetNode<Control>("LobbyOutlines").GetChildren().Cast<Panel>().ToArray();
        Check(boxes.Length == 15 && list.GetParent() is ScrollContainer, "Expected 15 lobbies in a scrolling list.");
        CheckCaptions(boxes, "kor");
        // A decoration before the captions must not change which labels get updated or positioned.
        var decoration = new Control();
        boxes[0].AddChild(decoration);
        boxes[0].MoveChild(decoration, 0);
        // Turkish needs ş, which is missing from the Korean title font.
        foreach (string language in LocManager.Languages.Prepend("tur").Distinct())
        {
            LocManager.Instance.SetLanguage(language);
            await Settle(tree);
            CheckCaptions(boxes, language);
            Check(first.HasFocus() && enumerations == 1 && reads.All(n => n == 2),
                $"Changing language to {language} disturbed focus or repeated Steam lookups.");
        }
        screen.QueueFree();
        await Settle(tree);
        // A freed list must no longer receive the game's locale callbacks.
        LocManager.Instance.SetLanguage("fra");
        await CheckFailedLookup(tree);
        GD.Print($"PASS  Captions and focus across {LocManager.Languages.Count} game locales");
    }

    private static async Task CheckFailedLookup(SceneTree tree)
    {
        // Let the game create a button, then fail the mod's lookup for the same player.
        var (screen, list) = SetUp(tree, null);
        await Settle(tree);
        SetRoster("error");
        var show = RequiredMethod(typeof(NJoinFriendScreen), "ShowFriends").CreateDelegate<Func<Task>>(screen);
        await show();
        await Settle(tree);
        Check(reads[0] == 2 && list.GetChildren().OfType<NJoinFriendButton>().Count() == 1 &&
            list.GetNodeOrNull("LobbyOutlines") == null, "A failed lookup should leave the original button unboxed.");

        int sorts = 0;
        list.SortChildren += () => sorts++;
        LocManager.Instance.SetLanguage("eng");
        await Settle(tree);
        Check(sorts == 0, "A language change triggered layout after a lookup failure.");

        tree.Root.RemoveChild(screen);
        tree.Root.AddChild(screen);
        await Settle(tree);
        sorts = 0;
        LocManager.Instance.SetLanguage("fra");
        await Settle(tree);
        Check(sorts == 0, "Returning to the tree reactivated a failed list's language listener.");
        screen.QueueFree();
        await Settle(tree);
    }

    internal static async void Run()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        try
        {
            string dir = Path.GetDirectoryName(OS.GetExecutablePath())!;
            const string marker = "__SOLO_DATA__";
            string template = File.ReadAllText(Path.Combine(dir, "report.template.html"));
            if (!template.Contains(marker))
                throw new InvalidDataException($"report.template.html is missing {marker}.");
            var scenarios = ReadScenarios(Path.Combine(dir, "Scenarios.txt")).ToArray();
            if (scenarios.Length == 0) throw new FormatException("Scenarios.txt needs at least one scenario.");

            // Load the mod in the game's assembly context so both use the same types.
            var context = AssemblyLoadContext.GetLoadContext(typeof(NJoinFriendScreen).Assembly)!;
            var mod = context.LoadFromAssemblyPath(Path.Combine(dir, "FriendsByLobby.dll"));
            var modVersion = mod.GetName().Version!.ToString(3);
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "FriendsByLobby.json")));
            Check(manifest.RootElement.GetProperty("version").GetString() == modVersion,
                "The mod DLL and manifest have different versions.");
            using var build = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "release_info.json")));
            // Loading the DLL directly bypasses the game's minimum version check.
            var gameVersion = build.RootElement.GetProperty("version").GetString()!;
            var minimum = manifest.RootElement.GetProperty("min_game_version").GetString()!;
            Check(SemanticVersion.FromString(gameVersion).CompareTo(SemanticVersion.FromString(minimum)) >= 0,
                $"The mod requires game version {minimum} or later. Installed version is {gameVersion}.");
            InstallPatches(mod);
            await CheckTitleCompatibility(tree, null);
            await CheckTitleCompatibility(tree, new Control());

            var (screen, list) = SetUp(tree, new Label());
            // A focusable stand-in makes any attempt to focus Refresh observable.
            var refresh = new Control { Name = "RefreshButton", FocusMode = Control.FocusModeEnum.All };
            screen.AddChild(refresh);
            refresh.Owner = screen;
            refresh.UniqueNameInOwner = true;
            var show = RequiredMethod(typeof(NJoinFriendScreen), "ShowFriends").CreateDelegate<Func<Task>>(screen);
            await Settle(tree);
            var cases = new List<object>();
            int testedButtons = 0;
            int totalBoxes = 0;
            foreach (var (title, reviewGroup, roster) in scenarios)
            {
                GD.Print("RUN   " + title);
                SetRoster(roster);
                int before = checks;
                var previous = list.GetChildren().OfType<NJoinFriendButton>().LastOrDefault();
                previous?.GrabFocus();
                await show();
                await Settle(tree);

                var buttons = list.GetChildren().OfType<NJoinFriendButton>().ToArray();
                if (previous is not null)
                    Check(tree.Root.GuiGetFocusOwner() == buttons.FirstOrDefault(),
                        "Focus should return to the first friend or clear when the list becomes empty.");
                var actual = buttons.Select(button => Index(button.PlayerId)).ToArray();
                var outlines = list.GetNodeOrNull<Control>("LobbyOutlines");
                var boxes = outlines?.GetChildren().OfType<Panel>().ToArray() ?? [];
                bool scrolling = list.GetParent() is ScrollContainer sc && sc.GetVScrollBar().Visible;
                var memberships = CheckLayout(boxes, buttons, actual, scrolling);
                Check(screen.GetNode<Control>("%NoFriendsText").Visible == (buttons.Length == 0),
                    "The empty-state message does not match the roster.");
                foreach (var button in buttons)
                {
                    selected = 0;
                    connections = 0;
                    button.EmitSignal(NClickableControl.SignalName.Released, button);
                    Check(connections == 1 && selected == button.PlayerId, $"Wrong Join target for {button.Name}.");
                }
                testedButtons += buttons.Length;
                totalBoxes += boxes.Length;
                cases.Add(new
                {
                    title, reviewGroup, checks = checks - before, scrolling, boxes = boxes.Length,
                    input = rooms.Select((room, i) => new { name = Names[i], room, listed = created.Contains(i) }).ToArray(),
                    display = actual.Select((i, j) => new { name = Names[i], group = memberships[j], room = rooms[i] }).ToArray()
                });
                GD.Print($"PASS  {title}   ·   Buttons {buttons.Length}   ·   Lobby boxes {boxes.Length}");
            }

            screen.QueueFree();
            await Settle(tree);
            await CheckLanguages(tree, dir);
            var data = JsonSerializer.Serialize(new { gameVersion, modVersion, cases, checks, testedButtons, totalBoxes });
            File.WriteAllText(Path.Combine(dir, "Results.html"), template.Replace(marker, data));
            GD.Print($"SOLO PASS  {cases.Count} scenario{(cases.Count == 1 ? "" : "s")} • " +
                $"{testedButtons} Join target{(testedButtons == 1 ? "" : "s")} • {checks} checks");
            tree.Quit();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("SOLO FAIL  " + e);
            tree.Quit(1);
        }
    }
}
