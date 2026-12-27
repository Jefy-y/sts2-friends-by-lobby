using System.Diagnostics;
using System.IO.Compression;

// dotnet run supplies GameDir and sets the working directory to tests/Integration.
var temp = Directory.CreateTempSubdirectory("fbl-check-");
try
{
    if (args is not [var gameDir])
        throw new ArgumentException("Pass the path to the game's data_sts2_* folder.");
    var libraries = new DirectoryInfo(gameDir);
    if (!libraries.Exists || libraries.Parent == null || !libraries.Name.StartsWith("data_sts2_", StringComparison.Ordinal))
        throw new InvalidOperationException("Set GameDir to the native game's data_sts2_* folder.");
    var root = libraries.Parent.FullName;
    var engine = OperatingSystem.IsMacOS() ? Path.Combine(root, "..", "MacOS", "Slay the Spire 2")
        : Path.Combine(root, OperatingSystem.IsWindows() ? "SlayTheSpire2.exe" : "SlayTheSpire2");
    if (!File.Exists(engine))
        throw new FileNotFoundException($"Game executable not found at {engine}. Check GameDir.");
    var report = new FileInfo("Results.html");
    if (report.LinkTarget != null || Directory.Exists(report.FullName))
        throw new InvalidOperationException("Results.html must be a regular file.");

    // Godot locates the assembly by project name and the installed platform suffix.
    string data = Local(libraries.Name.Replace("data_sts2_", "data_SoloCheck_"));
    Directory.CreateDirectory(data);
    string executable = Local(OperatingSystem.IsWindows() ? "Check.exe" : "Check");
    File.Copy(engine, executable);
    foreach (var file in libraries.EnumerateFiles())
    {
        if (file.Extension is not (".dll" or ".dylib" or ".so")
            || file.Name.Contains("steam_api", StringComparison.OrdinalIgnoreCase)
            || file.Name is "SoloCheck.dll" or "FriendsByLobby.dll") continue;
        File.Copy(file.FullName, Path.Combine(data, file.Name));
    }
    foreach (string suffix in new[] { "runtimeconfig.json", "deps.json" })
        File.Copy(Path.Combine(libraries.FullName, $"sts2.{suffix}"), Path.Combine(data, $"SoloCheck.{suffix}"));
    File.Copy(Path.Combine(AppContext.BaseDirectory, "SoloCheck.dll"), Path.Combine(data, "SoloCheck.dll"));
    foreach (string file in new[] { "FriendsByLobby.dll", "FriendsByLobby.json" })
        File.Copy(Path.Combine(AppContext.BaseDirectory, file), Local(file));
    File.Copy(Path.Combine(root, "release_info.json"), Local("release_info.json"));
    File.Copy("Scenarios.txt", Local("Scenarios.txt"));
    File.Copy("report.template.html", Local("report.template.html"));

    // Only the empty test scene is loaded. Godot expects a script cache even here.
    using (var pack = ZipFile.Open(Local("empty.zip"), ZipArchiveMode.Create))
    {
        pack.CreateEntryFromFile("scene/project.godot", "project.godot");
        pack.CreateEntryFromFile("scene/empty.tscn", "empty.tscn");
        using var cache = new StreamWriter(pack.CreateEntry(".godot/global_script_class_cache.cfg").Open());
        cache.WriteLine("list=Array[Dictionary]([])");
    }

    Console.WriteLine("Friends by Lobby • Offline check • Simulated Steam data");
    await RunEngine(executable, Path.Combine(root, Path.GetFileNameWithoutExtension(engine) + ".pck"));
    File.Move(Local("Results.html"), report.FullName, overwrite: true);
    Console.WriteLine($"Open {report.FullName} to inspect each scenario.");
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine($"Solo Check failed. {e.Message}");
    Console.Error.WriteLine("Any existing Results.html is from a previous run.");
    return 1;
}
finally
{
    temp.Delete(recursive: true);
}

string Local(string name) => Path.Combine(temp.FullName, name);

async Task RunEngine(string executable, string gamePack)
{
    var start = new ProcessStartInfo(executable)
    {
        WorkingDirectory = temp.FullName,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        ArgumentList =
        {
            "--headless", "--main-pack", Local("empty.zip"), "--log-file", Local("engine.log"),
            "--fixed-fps", "60", "--disable-crash-handler"
        }
    };
    start.Environment["SOLO_GAME_PACK"] = gamePack;
    foreach (string key in new[] { "SteamAppId", "SteamGameId", "SteamOverlayGameId" })
        start.Environment.Remove(key);
    var home = Directory.CreateDirectory(Local("home"));
    foreach (string key in new[] { "HOME", "CFFIXED_USER_HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA",
        "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME" })
        start.Environment[key] = home.FullName;

    using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the game engine.");
    var output = process.StandardOutput.ReadToEndAsync();
    var errors = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(90_000))
    {
        process.Kill();
        await process.WaitForExitAsync();
        throw new TimeoutException("The game engine did not finish in 90 seconds.");
    }

    // Some GUI executables write Godot messages only to the log file.
    string log = await output;
    if (!log.Contains("SOLO PASS ") && File.Exists(Local("engine.log")))
        log = File.ReadAllText(Local("engine.log"));
    // Keep stderr last so failures stay visible even after a long list of passes.
    var lines = (log + "\n" + await errors).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    if (process.ExitCode != 0 || !lines.Any(line => line.StartsWith("SOLO PASS "))
        || new FileInfo(Local("Results.html")) is not { Exists: true, Length: > 0 })
        throw new InvalidOperationException(string.Join(Environment.NewLine, lines.TakeLast(30)));
    foreach (string line in lines.Where(line => line.StartsWith("PASS  ") || line.StartsWith("SKIP  ") || line.StartsWith("SOLO PASS ")))
        Console.WriteLine(line);
}
