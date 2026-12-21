using MegaCrit.Sts2.Core.Platform.Steam;
using Steamworks;

namespace FriendsByLobby;

// Isolate native Steam calls so lobby validation can run against simulated data.
internal interface ISteamClient
{
    bool Initialized { get; }
    CancellationToken DisconnectToken { get; }
    bool IsLoggedOn();
    bool TryGetFriendGame(CSteamID player, out FriendGameInfo_t game);
}

internal sealed class GameSteamClient : ISteamClient
{
    public bool Initialized => SteamInitializer.Initialized;
    public CancellationToken DisconnectToken => SteamInitializer.DisconnectToken;
    public bool IsLoggedOn() => SteamUser.BLoggedOn();
    public bool TryGetFriendGame(CSteamID player, out FriendGameInfo_t game) =>
        SteamFriends.GetFriendGamePlayed(player, out game);
}

internal sealed class SteamLobbies(ISteamClient steam)
{
    private const ulong GameId = 2868840; // Slay the Spire 2 on Steam

    internal bool Available => steam.Initialized
        && !steam.DisconnectToken.IsCancellationRequested
        && steam.IsLoggedOn();

    // Zero represents an unavailable or invalid lobby and is excluded from grouping.
    internal ulong Read(ulong playerId)
    {
        var id = new CSteamID(playerId);
        if (!id.IsValid() || !id.BIndividualAccount()
            || !steam.TryGetFriendGame(id, out var game)
            || game.m_gameID.m_GameID != GameId) return 0;

        var lobby = game.m_steamIDLobby;
        return lobby.IsValid() && lobby.IsLobby() ? lobby.m_SteamID : 0;
    }
}

// Indices refer to the original button order. Each account counts once.
// Duplicate buttons and buttons without a valid lobby stay unboxed.
internal sealed record Grouping(int[][] Lobbies, int[] Unboxed)
{
    internal IEnumerable<int> DisplayOrder => Lobbies.SelectMany(room => room).Concat(Unboxed);

    internal static Grouping Build(IReadOnlyList<ulong> players, Func<ulong, ulong> read)
    {
        var indices = Enumerable.Range(0, players.Count);
        var seen = new HashSet<ulong>();

        var lobbies = indices
            .Where(i => players[i] != 0 && seen.Add(players[i]))
            .GroupBy(i => read(players[i]))
            .Where(room => room.Key != 0)
            .Select(room => room.ToArray())
            .ToArray();

        var boxed = lobbies.SelectMany(room => room).ToHashSet();
        var unboxed = indices.Where(i => !boxed.Contains(i)).ToArray();
        return new Grouping(lobbies, unboxed);
    }
}
