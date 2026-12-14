# Composite defence: safe versus transparent

The course asks for an implementation change during the defence (visibility or
safety) and an explanation of the difference from Decorator. This project prepares
the safety alternative. Practise both builds; the live explanation and switch
still have to be demonstrated to the teacher.

## 1. Show the default safe implementation

Open `Game/AI/AttackStrategies.cs`: `IAttackStrategy` normally declares only `Attack`.
Open `Game/AI/CompositeAttack.cs`: child management is public only on the composite.

```csharp
var group = new CompositeAttack(new AimedShotAttack(1, 300));
group.Add(new LandingRingAttack(8, 240));
IAttackStrategy component = group;
// component.Add(...) would be a compile error in the safe build.
```

Safety here means that leaves cannot be asked to manage children through the common
interface. This is distinct from the additional null/cycle/execution guards.
The cost: a client that wants to edit children needs a CompositeAttack reference.

Run:

```powershell
dotnet run -- --demo composite
```

The output says SAFE, adds and removes a child, and demonstrates cycle rejection.
The public Children property is a read-only view; the underlying List is private.
Changing visibility of that view is a separate encapsulation decision, not the
definition of the safe/transparent Composite distinction.

## 2. Change the compiled implementation during the defence

`Isaac.csproj` enables the `COMPOSITE_TRANSPARENT` compiler symbol when the
`CompositeSafety` build property is `Transparent`. The conditional section inside
`IAttackStrategy` then adds Add, Remove and GetChild to the common interface.
This is a compile-time implementation switch, not a runtime flag or a second
attack subsystem. Show the interface section to explain exactly what changes.

```powershell
dotnet run -p:CompositeSafety=Transparent -- --demo composite
```

The output now says TRANSPARENT. The demo edits a group through an IAttackStrategy
reference and calls Add on a leaf through the same interface. The leaf throws
NotSupportedException, which the demo catches and displays.

```csharp
IAttackStrategy group = new CompositeAttack();
group.Add(new AimedShotAttack(1, 300)); // Works in the transparent build.
IAttackStrategy leaf = new AimedShotAttack(1, 300);
leaf.Add(new LandingRingAttack(8, 240)); // Throws NotSupportedException.
```

C# default interface implementations supply the unsupported-operation behavior
for leaves, so the leaf classes and the Template Method hierarchy need no edits.
If the teacher requires a source edit rather than a build-property switch, the
same transformation is to include those three conditional interface declarations
unconditionally (and run the demo/tests with the transparent build property).

| Choice | Safe | Transparent |
|---|---|---|
| Interface available on every component | Attack only | Attack + Add + Remove + GetChild |
| Calling Add through IAttackStrategy | Compile error | Compiles |
| Calling Add on a leaf through that interface | Cannot be expressed | Runtime exception |
| Editing a group | Requires composite reference | Common interface suffices |

## 3. Explain the difference from Decorator

| Composite in this game | Decorator in this game |
|---|---|
| IAttackStrategy is the component | IStats is the component |
| CompositeAttack contains zero or more children | StatsDecorator wraps one IStats |
| Attack delegates to every child in order | Concrete decorators alter selected stat values |
| Represents a part-whole hierarchy | Adds responsibilities through wrapping |
| Groups may contain other groups | Decorators may wrap other decorators |

Both use composition and a shared component interface. Their purpose and delegation
are different: running a group of attacks versus modifying the values of one wrapped
stats component. Composite does not automatically modify each child's behavior.

Suggested explanation:

"I use safe Composite by default: only attack groups expose child-management methods.
For the transparent variant I put those operations on the component interface, so
clients can edit a group without knowing its concrete type. The drawback is that a
leaf must reject the same calls at runtime. My Composite runs multiple child attacks,
whereas my Decorator wraps one stats object and changes selected values."

## Checks and returning to normal gameplay

Close any running game before rebuilding its executable. Do not use --no-build when
switching modes; it would run the previously compiled variant.

```powershell
dotnet run --project tests/CompositeChecks/CompositeChecks.csproj
dotnet run --project tests/CompositeChecks/CompositeChecks.csproj -p:CompositeSafety=Transparent
dotnet run -- --demo composite
```

The first two commands check the same attack behavior in both modes plus each mode's
interface contract. The final command rebuilds the default safe mode. Existing enemy
constructors, factory products and phase transitions work in both modes.

UML: `composite-class-diagram.mmd` shows the default safe design;
`composite-transparent-class-diagram.mmd` shows the defence variant.
