namespace Isaac.Game.Entities;

/// <summary>
/// MEMENTO pattern, the Memento: a saved copy of a player, made by <see cref="Player.Save"/>.
/// It has no members on purpose: whoever keeps it (the Caretaker) can store it and hand it
/// back to <see cref="Player.Restore"/>, but can't read or change what is inside.
/// The real data is in a private class inside Player.
/// </summary>
public interface IPlayerMemento
{
}
