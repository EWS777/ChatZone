namespace ChatZone.Shared.Hubs;

// Single and group chats may have the id's, it should be separated
public static class ChatGroupNames
{
    public static string Single(int idChat) => $"single-{idChat}";
    public static string Group(int idChat) => $"group-{idChat}";
    public static string For(int idChat, bool isSingleChat) => isSingleChat ? Single(idChat) : Group(idChat);
}
