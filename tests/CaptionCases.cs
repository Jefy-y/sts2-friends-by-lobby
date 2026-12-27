// Shared by the formatter tests and the in-game checks for one- and two-friend lobbies.
internal static class CaptionCases
{
    internal static readonly Dictionary<string, (string Lobby, string One, string Two)> ByLanguage = new()
    {
        ["eng"] = ("Lobby", "1 friend", "2 friends"),
        ["ara"] = ("الردهة", "الأصدقاء: 1", "الأصدقاء: 2"),
        ["deu"] = ("Lobby", "1 Freund", "2 Freunde"),
        ["esp"] = ("Sala", "1 amigo", "2 amigos"),
        ["fra"] = ("Partie", "1 ami", "2 amis"),
        ["ind"] = ("Lobi", "1 teman", "2 teman"),
        ["ita"] = ("Lobby", "1 amico", "2 amici"),
        ["jpn"] = ("ロビー", "フレンド1人", "フレンド2人"),
        ["kor"] = ("로비", "친구 1명", "친구 2명"),
        ["pol"] = ("Poczekalnia", "1 znajomy", "2 znajomych"),
        ["ptb"] = ("Sala", "1 amigo", "2 amigos"),
        ["rus"] = ("Лобби", "1 друг", "2 друга"),
        ["spa"] = ("Sala", "1 amigo", "2 amigos"),
        ["tha"] = ("ห้อง", "เพื่อน 1 คน", "เพื่อน 2 คน"),
        ["tur"] = ("Lobi", "1 arkadaş", "2 arkadaş"),
        ["zhs"] = ("房间", "1 位好友", "2 位好友"),
        ["zht"] = ("大廳", "1 位好友", "2 位好友")
    };
}
