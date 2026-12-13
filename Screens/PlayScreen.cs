using Isaac.Core;
using Isaac.Game;
using Isaac.Net;
using Isaac.Rendering;
using Raylib_cs;

namespace Isaac.Screens;

/// <summary>MEDIATOR pattern, a Colleague: runs and draws the current session. Does nothing while there is none.</summary>
public sealed class PlayScreen(IScreenMediator mediator)
{
    private bool _suspended;

    public IGameSession? Session { get; private set; }

    public void Show(IGameSession session)
    {
        Session?.Dispose();
        Session = session;
    }

    public void Close()
    {
        Session?.Dispose();
        Session = null;
    }

    public void Restart() => Session?.RequestRestart();

    /// <summary>Something is open on top of the game: ignore Esc, and pause if the session allows it.</summary>
    public void Suspend() => SetSuspended(true);

    public void Resume() => SetSuspended(false);

    private void SetSuspended(bool suspended)
    {
        _suspended = suspended;
        if (Session != null) Session.Paused = suspended;
    }

    public void Update(float dt)
    {
        if (Session == null) return;

        if (!_suspended && Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            mediator.LeaveGame();
            return;
        }

        Session.Update(dt, PlayerInput.ReadKeyboard());

        if (Session.Error != null)
        {
            mediator.LeaveGame(Session.Error);
            return;
        }

        if (Session.IsHost && Session.Latest?.GameOver == true && Raylib.IsKeyPressed(KeyboardKey.R))
            mediator.RestartRun();
    }

    public void Draw()
    {
        if (Session == null) return;

        var snapshot = Session.Latest;
        if (snapshot == null)
        {
            Renderer.DrawCentered(Session.Status, Config.ScreenH / 2 - 20, 28, Renderer.Text);
            Renderer.DrawCentered("Esc to cancel", Config.ScreenH / 2 + 20, 18, Renderer.TextDim);
            return;
        }

        // Sent by the WorldProxy until enough players have joined for the match to start.
        if (snapshot.Waiting)
        {
            Renderer.DrawCentered(
                $"Waiting for players ({snapshot.PlayersJoined}/{snapshot.PlayersNeeded})",
                Config.ScreenH / 2 - 20, 28, Renderer.Text);
            Renderer.DrawCentered("The match starts when enough players have joined. Esc to leave",
                Config.ScreenH / 2 + 20, 18, Renderer.TextDim);
            Raylib.DrawText(Session.Status, 8, Config.ScreenH - 20, 12, new Color(255, 255, 255, 90));
            return;
        }

        Renderer.Draw(snapshot, Session.LocalPlayerId);

        if (snapshot.GameOver)
        {
            string hint = Session.IsHost ? "Press R to restart, Esc for menu" : "Waiting for host to restart...";
            Renderer.DrawCentered(hint, Config.ScreenH / 2 + 60, 20, Renderer.TextDim);
        }
        string status = Session.Paused ? $"{Session.Status} (paused)" : Session.Status;
        Raylib.DrawText(status, 8, Config.ScreenH - 20, 12, new Color(255, 255, 255, 90));
    }
}
