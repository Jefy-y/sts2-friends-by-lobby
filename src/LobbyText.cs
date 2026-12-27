namespace FriendsByLobby;

internal static class LobbyText
{
    // Slay the Spire 2 uses three-letter codes, including spa (Spain) and esp (Latin America).
    internal static (string Lobby, string Friends) Captions(string? language, int number, int count) =>
        language switch
        {
            "ara" => ($"الردهة {number}", $"الأصدقاء: {count}"),
            "deu" => ($"Lobby {number}", count == 1 ? "1 Freund" : $"{count} Freunde"),
            "esp" or "spa" or "ptb" => ($"Sala {number}", count == 1 ? "1 amigo" : $"{count} amigos"),
            "fra" => ($"Partie {number}", count == 1 ? "1 ami" : $"{count} amis"),
            "ind" => ($"Lobi {number}", $"{count} teman"),
            "ita" => ($"Lobby {number}", count == 1 ? "1 amico" : $"{count} amici"),
            "jpn" => ($"ロビー {number}", $"フレンド{count}人"),
            "kor" => ($"로비 {number}", $"친구 {count}명"),
            "pol" => ($"Poczekalnia {number}", count == 1 ? "1 znajomy" : $"{count} znajomych"),
            "rus" => ($"Лобби {number}", $"{count} {RussianFriends(count)}"),
            "tha" => ($"ห้อง {number}", $"เพื่อน {count} คน"),
            "tur" => ($"Lobi {number}", $"{count} arkadaş"),
            "zhs" => ($"房间 {number}", $"{count} 位好友"),
            "zht" => ($"大廳 {number}", $"{count} 位好友"),
            _ => ($"Lobby {number}", count == 1 ? "1 friend" : $"{count} friends")
        };

    private static string RussianFriends(int count) => (count % 100, count % 10) switch
    {
        (>= 11 and <= 14, _) => "друзей",
        (_, 1) => "друг",
        (_, >= 2 and <= 4) => "друга",
        _ => "друзей"
    };
}
