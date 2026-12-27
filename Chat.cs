using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

partial class Program
{
    static bool chatOpen = false;
    static string chatInput = "";
    static string chatMessage = "";
    static float chatMessageTimer = 0f;
    const int ChatMaxLength = 60;

    // Returns true when the chat used the keyboard this frame.
    static bool UpdateChat(float dt)
    {
        if (chatMessageTimer > 0f) chatMessageTimer -= dt;

        if (!chatOpen)
        {
            if (IsGuiOpen()) return false;
            if (!IsKeyPressed(KeyboardKey.Enter) && !IsKeyPressed(KeyboardKey.Slash)) return false;

            chatOpen = true;
            chatInput = "";
            SetExitKey(KeyboardKey.Null); // Esc closes the chat, not the game
            if (IsKeyPressed(KeyboardKey.Slash)) ReadChatChars();
            return true;
        }

        ReadChatChars();

        if (IsKeyPressed(KeyboardKey.Backspace))
        {
            if (chatInput.Length > 0) chatInput = chatInput[..^1];
            else CloseChat();
        }
        else if (IsKeyPressed(KeyboardKey.Enter))
        {
            RunCommand(chatInput.Trim().ToLowerInvariant());
            CloseChat();
        }
        else if (IsKeyPressed(KeyboardKey.Escape))
        {
            CloseChat();
        }
        return true;
    }

    static void ReadChatChars()
    {
        for (int c = GetCharPressed(); c > 0; c = GetCharPressed())
            if (c >= 32 && c < 127 && chatInput.Length < ChatMaxLength)
                chatInput += (char)c;
    }

    static void CloseChat()
    {
        chatOpen = false;
        SetExitKey(KeyboardKey.Escape);
    }

    static void RunCommand(string command)
    {
        if (command.Length == 0) return;

        string[] parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        switch (parts)
        {
            case ["/cheats", "on"]:
                player.CheatsEnabled = true;
                ShowChatMessage("Cheats on");
                break;
            case ["/cheats", "off"]:
                player.DisableCheats();
                ShowChatMessage("Cheats off");
                break;
            case ["/gamemode" or "/time", ..] when !player.CheatsEnabled:
                ShowChatMessage("Cheats are off. Type /cheats on");
                break;
            case ["/gamemode", "creative" or "survival"]:
                player.SetCreative(parts[1] == "creative");
                ShowChatMessage($"Gamemode set to {parts[1]}");
                break;
            case ["/gamemode", ..]:
                ShowChatMessage("Usage: /gamemode <creative|survival>");
                break;
            case ["/time", "set", var marker] when GetTimeMarker(marker) is float time:
                timeOfDay = time;
                ShowChatMessage($"Time set to {marker}");
                break;
            case ["/time", ..]:
                ShowChatMessage("Usage: /time set <sunrise|day|noon|sunset|night|midnight>");
                break;
            case ["/help"]:
                ShowChatMessage("/cheats on|off, /gamemode <mode>, /time set <marker>");
                break;
            default:
                ShowChatMessage("Unknown command. Type /help");
                break;
        }
    }

    // timeOfDay runs 0..1 over 24 hours, so 0.5 is noon.
    static float? GetTimeMarker(string marker) => marker switch
    {
        "sunrise" => 6f / 24f,
        "day" => 7f / 24f,
        "noon" => 12f / 24f,
        "sunset" => 18f / 24f,
        "night" => 19f / 24f,
        "midnight" => 0f,
        _ => null
    };

    static void ShowChatMessage(string message)
    {
        chatMessage = message;
        chatMessageTimer = 4f;
    }

    static void DrawChat()
    {
        if (chatMessageTimer > 0f)
            DrawText(chatMessage, 10, 540, 20, Color.Yellow);

        if (!chatOpen) return;
        DrawRectangle(6, 565, 700, 30, new Color(0, 0, 0, 170));
        DrawText($"> {chatInput}_", 14, 571, 20, Color.White);
    }
}
