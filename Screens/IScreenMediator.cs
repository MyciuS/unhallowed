using Isaac.Net;

namespace Isaac.Screens;

/// <summary>
/// MEDIATOR pattern, the Mediator: everything the menu, the game screen and the dev console can ask
/// for that involves one of the others. They only know this interface, never each other.
/// Unlike an event on the EventBus (OBSERVER pattern), each call is a request to one known object
/// that decides what every participant does next, and in which order.
/// </summary>
public interface IScreenMediator
{
    /// <summary>Leaves the menu and plays <paramref name="session"/>.</summary>
    void StartSession(IGameSession session);

    /// <summary>Ends the current session and goes back to the menu.</summary>
    /// <param name="notice">Shown in the menu, e.g. why the connection ended.</param>
    void LeaveGame(string? notice = null);

    /// <summary>Starts the current session's run over.</summary>
    void RestartRun();

    /// <summary>The dev console was opened or closed on top of whatever is showing.</summary>
    void ConsoleToggled(bool open);

    void Quit();
}
