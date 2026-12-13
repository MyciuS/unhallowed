using Isaac.Game.Entities;

namespace Isaac.Game.Visitors;

/// <summary>
/// VISITOR pattern, the Element: something in the room that visitors can be sent to. Each class
/// implements <see cref="Accept"/> with the same line, <c>visitor.Visit(this)</c>, but <c>this</c>
/// has a different type in each one, so each calls a different Visit method (double dispatch).
/// </summary>
public interface IEntity
{
    void Accept(IEntityVisitor visitor);
}

/// <summary>
/// VISITOR pattern, the Visitor: one operation over everything in a room, with one method per
/// entity type. A new operation is a new visitor, and no entity class has to change. The price is
/// that a new entity type needs a new method in every visitor.
/// </summary>
public interface IEntityVisitor
{
    void Visit(Player player);
    void Visit(Enemy enemy);
    void Visit(Tear tear);
    void Visit(Pickup pickup);
}
