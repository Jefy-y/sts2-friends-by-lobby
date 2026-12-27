# Friends by Lobby

See which Steam friends share a lobby in **Slay the Spire 2 → Multiplayer → Join**. Only you need to install the mod.

<p align="center">
  <img src="docs/join-screen.png" width="640" alt="Alex and Casey share Lobby 1. Bo is the only friend listed in Lobby 2."><br>
  <em>Illustration of the multiplayer Join screen.</em>
</p>

## Install

Friends by Lobby requires Slay the Spire 2 **0.111.1** or later.

1. Download and unzip the portable release (`FriendsByLobby-*-portable.zip`).
2. Quit the game. In Steam, right-click **Slay the Spire 2** and select **Manage → Browse local files**.
3. Find or create the `mods` folder.
   - On **Linux and Windows**, look for `mods` directly inside the folder Steam opened.
   - On **macOS**, right-click `SlayTheSpire2.app`, select **Show Package Contents** and go to `Contents/MacOS/mods`.
4. Copy the extracted `FriendsByLobby` folder into `mods`. Check that `mods/FriendsByLobby/` directly contains `FriendsByLobby.dll` and `FriendsByLobby.json`.
5. Launch the game through Steam, enable **Friends by Lobby** and restart if prompted.

Lobby labels and friend counts follow the game's language setting and fall back to English. Each box counts your listed friends in a lobby, even if there’s only one. Buttons without a valid lobby ID stay unboxed. Select **Refresh** after friends change lobbies.

**To uninstall**, quit the game and delete `mods/FriendsByLobby/`.

## Support

Questions and bug reports are welcome on [GitHub Issues](https://github.com/Jefy-y/sts2-friends-by-lobby/issues).

## Build and test

Developers need the **.NET 10 SDK** and a local Steam copy of the game. For a custom Steam library, set the `GameDir` environment variable to the full path of the `data_sts2_*` folder containing `sts2.dll`.

Run these commands from the repository root.

```sh
dotnet build FriendsByLobby.sln -c Release
dotnet run --project tests/Unit -c Release
dotnet run --project tests/Integration -c Release
```

Copy the mod DLL and JSON from `src/bin/Release/net9.0/` into `mods/FriendsByLobby/` to install your build.

[Solo Check](tests/Integration/README.md) tests the Join screen with simulated Steam friends and writes its report to `tests/Integration/Results.html`.

## Acknowledgements

Developed with AI assistance.
