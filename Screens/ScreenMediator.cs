using Isaac.DevTools;
using Isaac.Net;

namespace Isaac.Screens;

/// <summary>
/// MEDIATOR pattern, the Concrete Mediator: knows the <see cref="Isaac.Menu"/>, the
/// <see cref="PlayScreen"/> and the <see cref="DevConsole"/> (the Colleagues), and holds every rule
/// about how one of them affects the others.
/// </summary>
public sealed class ScreenMediator : IScreenMediator
{
    public ScreenMediator()
    {
        Menu = new Menu(this);
        Play = new PlayScreen(this);
        Console = new DevConsole(this);
    }

    public Menu Menu { get; }
    public PlayScreen Play { get; }
    public DevConsole Console { get; }
    public bool QuitRequested { get; private set; }

    public void StartSession(IGameSession session)
    {
        Menu.Hide();
        Play.Show(session);
        Console.UseSession(session);
    }

    public void LeaveGame(string? notice = null)
    {
        Console.UseSession(null);
        Play.Close();
        Menu.Show(notice);
    }

    public void RestartRun()
    {
        Play.Restart();
        // The restart replaces every player, so the old cheats have nothing left to undo.
        Console.ForgetHistory();
    }

    public void ConsoleToggled(bool open)
    {
        // The keys belong to the console while it is open: its Esc must not also leave the game.
        Menu.AcceptsInput = !open;
        if (open) Play.Suspend();
        else Play.Resume();
    }

    public void Quit() => QuitRequested = true;
}
