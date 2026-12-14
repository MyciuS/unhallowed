# Composite: enemy attack trees

The enemy attack subsystem now implements Composite alongside Strategy and Template
Method. A group of attacks implements the same interface as one attack, and a group
can contain other groups.

| Pattern role | Project class |
|---|---|
| Component | `IAttackStrategy`, with `Attack(self, target, world, dt)` |
| Composite | `CompositeAttack` |
| Leaves | `AimedShotAttack`, `SpitSprayAttack`, `LandingRingAttack` |
| Client | `Enemy.Update` |

## Runtime flow

An enemy constructor supplies its existing movement strategy and attack arguments.
`Enemy` creates a root `CompositeAttack` from those arguments and stores it through
`IAttackStrategy`. In each update it selects the nearest player, runs movement,
invokes the root once, then integrates the enemy's position. The composite delegates
to each child in order, passing exactly the same arguments. If a child is another
composite, that child delegates recursively. An empty group performs no attacks.

Monstro's first phase keeps spray followed by aimed shot. Its enraged phase keeps
landing ring followed by aimed shot. `SetBehaviour` replaces the attack tree once
when the phase changes and still resets `Height` to zero. Normal updates reuse the
same tree and leaf objects, so their cooldowns and ring rotation persist.

## Compatibility with existing patterns

- Strategy: enemies still use `IAttackStrategy` and `IMovementStrategy`.
- Template Method: `CooldownAttack.Attack`, `CanFire` and `Fire` are unchanged.
  The composite calls each cooldown leaf's template method normally.
- Abstract Factory: factory methods and product constructors are unchanged.
- Iterator, Command, Proxy and networking: no changes to their production code.

`Enemy.Attacks` remains a read-only view of the root's immediate children for existing
callers. `Enemy.Attack` exposes the root through the component interface. The existing
`params IAttackStrategy[]` constructor and `SetBehaviour` signatures are preserved.

## Example of a nested tree

```csharp
IAttackStrategy attacks = new CompositeAttack(
    new CompositeAttack(
        new AimedShotAttack(1, 300),
        new SpitSprayAttack(5, 1, 25, 200, 300)),
    new LandingRingAttack(8, 240));

attacks.Attack(enemy, target, world, dt);
```

The root contains a cooldown group and a landing-triggered attack. The enemy does
not need a separate execution path for this tree versus an individual leaf.
The gameplay bosses use a simple two-leaf root to retain their existing behavior;
the console demo demonstrates nesting without altering game balance.

## Ownership and structure

The default build is a **safe Composite**: `Add`, `Remove` and `GetChild` belong to
`CompositeAttack`, while `IAttackStrategy` exposes only `Attack`. A leaf has no
child-management API. `Children` is a live read-only view of a private List; callers
must use the validated management methods rather than editing that List directly.

`Add` rejects null and direct/indirect cycles. `Remove` returns whether a child was
found. `GetChild` uses a zero-based index. Edits and recursive reentry are rejected
while that group is executing. A finally block releases the guard even if a leaf
throws. These guards do not make the tree thread-safe: use it on the game thread,
as before. Each enemy must own fresh leaf instances; sharing a cooldown leaf between
enemies would share its timer. Duplicate child references are allowed and execute
once per position; avoid them when independent cooldowns are intended.

A prepared **transparent** build places management operations on `IAttackStrategy`
too. Composites implement them normally; leaves inherit default methods that throw
`NotSupportedException`. This gives a uniform API at the cost of runtime failures
for invalid leaf operations. `CooldownAttack` and its template steps stay unchanged.
See `composite-defence.md` for the live switch, commands and Decorator comparison.

## Demonstration and checks

Run `dotnet run -- --demo composite` or select Composite in the F6 Patterns tab.
The demo passes a single leaf, a nested composite and an empty group to the same
client method, then shows Monstro's phase change.

Run `dotnet run --project tests/CompositeChecks/CompositeChecks.csproj` for checks
covering ordered nested calls, argument forwarding, safe child management, cycles,
empty groups, cooldown and eligibility rules, boss phase changes and both enemy factories.
See `composite-class-diagram.mmd` for the UML.
