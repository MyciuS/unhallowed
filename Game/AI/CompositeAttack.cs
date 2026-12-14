using Isaac.Game.Entities;

namespace Isaac.Game.AI;

/// <summary>
/// COMPOSITE: a group is itself an attack, so children can be individual attacks or nested groups.
/// SAFE COMPOSITE: child management belongs to this class, not to the leaf interface.
/// A read-only view protects the list; Add rejects cycles and execution-time edits are blocked.
/// Each enemy must own its attack tree because leaf strategies contain mutable cooldown state.
/// </summary>
public sealed class CompositeAttack : IAttackStrategy
{
    private readonly List<IAttackStrategy> _children = new();
    private bool _isAttacking;

    public CompositeAttack(params IAttackStrategy[] children)
    {
        ArgumentNullException.ThrowIfNull(children);
        Children = _children.AsReadOnly();
        foreach (var child in children) Add(child);
    }

    public IReadOnlyList<IAttackStrategy> Children { get; }

    public void Add(IAttackStrategy child)
    {
        ArgumentNullException.ThrowIfNull(child);
        EnsureNotAttacking();
        if (ReferenceEquals(child, this) || child is CompositeAttack group && group.Contains(this))
            throw new ArgumentException("Adding this child would create an attack cycle.", nameof(child));
        _children.Add(child);
    }

    public bool Remove(IAttackStrategy child)
    {
        ArgumentNullException.ThrowIfNull(child);
        EnsureNotAttacking();
        return _children.Remove(child);
    }

    public IAttackStrategy GetChild(int index) => _children[index];

    public void Attack(Enemy self, Player? target, World world, float dt)
    {
        EnsureNotAttacking();
        _isAttacking = true;
        try
        {
            foreach (var child in _children)
                child.Attack(self, target, world, dt);
        }
        finally
        {
            _isAttacking = false;
        }
    }

    private void EnsureNotAttacking()
    {
        if (_isAttacking)
            throw new InvalidOperationException("An executing attack group cannot be edited or reentered.");
    }

    private bool Contains(CompositeAttack target)
    {
        var pending = new Stack<CompositeAttack>();
        var seen = new HashSet<CompositeAttack>(ReferenceEqualityComparer.Instance);
        pending.Push(this);
        while (pending.TryPop(out var group))
        {
            if (ReferenceEquals(group, target)) return true;
            if (!seen.Add(group)) continue;
            foreach (var child in group._children)
                if (child is CompositeAttack nested) pending.Push(nested);
        }
        return false;
    }
}
