using Steamworks;

namespace FriendsByLobby.Tests;

internal sealed class MockSteam : ISteamClient
{
    public bool Initialized { get; set; }
    public CancellationToken DisconnectToken { get; set; }
    public bool Connected { get; set; } = true;
    public int LoginChecks { get; private set; }
    public Dictionary<ulong, (ulong App, ulong Lobby)> Data { get; } = [];
    public List<ulong> Reads { get; } = [];

    public bool IsLoggedOn()
    {
        LoginChecks++;
        return Connected;
    }

    public bool TryGetFriendGame(CSteamID player, out FriendGameInfo_t game)
    {
        Reads.Add(player.m_SteamID);
        if (!Data.TryGetValue(player.m_SteamID, out var record))
        {
            game = default;
            return false;
        }

        game = new FriendGameInfo_t
        {
            m_gameID = new CGameID(record.App),
            m_steamIDLobby = new CSteamID(record.Lobby)
        };
        return true;
    }
}
