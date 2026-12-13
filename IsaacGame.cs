using Isaac.Core;
using Isaac.Net;
using Isaac.Rendering;
using Isaac.Screens;
using Raylib_cs;

namespace Isaac;

/// <summary>Owns the window and main loop. What is on screen is up to the <see cref="ScreenMediator"/>.</summary>
public sealed class IsaacGame
{
    private readonly ScreenMediator _screens = new();

    public void StartSession(IGameSession session) => _screens.StartSession(session);

    public void Run()
    {
        Raylib.SetConfigFlags(ConfigFlags.VSyncHint | ConfigFlags.Msaa4xHint);
        Raylib.InitWindow(Config.ScreenW, Config.ScreenH, "Isaac Co-op");
        Raylib.SetExitKey(KeyboardKey.Null); // Esc is used for menus
        Raylib.SetTargetFPS(144);
        GameLogger.Instance.Log("Game started");

        while (!_screens.QuitRequested && !Raylib.WindowShouldClose())
        {
            float dt = MathF.Min(Raylib.GetFrameTime(), 0.1f);
            _screens.Menu.Update();
            _screens.Play.Update(dt);
            // Last: the Esc that closes the console must not also leave the game in the same frame.
            _screens.Console.Update();

            Raylib.BeginDrawing();
            Raylib.ClearBackground(Renderer.Background);
            _screens.Menu.Draw();
            _screens.Play.Draw();
            _screens.Console.Draw();
            Raylib.EndDrawing();
        }

        _screens.Play.Close();
        Raylib.CloseWindow();
        GameLogger.Instance.Log("Game closed");
    }
}
