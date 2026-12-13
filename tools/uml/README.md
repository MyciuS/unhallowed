# UML generator

MagicDraw can't reverse-engineer C# (its code engineering only covers Java, C++, CORBA IDL and XML
Schema), so this folder does it instead:

1. `extract/` reads the game's C# sources with Roslyn (the C# compiler's parser) and writes every
   type, attribute, operation, base type and create/use dependency to `model.json`.
2. `Build.groovy` runs MagicDraw in batch mode, through its OpenAPI, and builds the model from that
   JSON:
   - one package per namespace
   - all classes with their members
   - generalizations, interface realizations and associations, with composition/aggregation where
     the code owns the object
   - laid-out class diagrams: the main classes, the whole game, and a *before* and *after* diagram
     for each of Prototype, Facade, Bridge, State and Flyweight, plus *Command - class diagram*
   - the Monstro boss's state machine ("Monstro fight": 5 states, 7 transitions), owned by
     `MonstroEnemy` (`docs/uml/state-machine.png`)

   It saves `docs/uml/Isaac-Coop-model.mdzip` and exports the diagrams as PNG.

Run it after changing the code, from Git Bash:

```bash
tools/uml/generate.sh
```

It needs the .NET SDK and a licensed Magic Systems of Systems Architect 2026x. Set `MAGICDRAW_HOME`
if it isn't installed in `D:/MSOSA` or `C:/Program Files/Magic Systems of Systems Architect`. MagicDraw can stay open while it runs: the batch copy is a
separate instance.

To add a diagram for a new pattern, copy `fillAfterDiagram` in `Build.groovy` and list that
pattern's classes.

## Adding Facade and Bridge to the team's Teamwork Cloud project

`AddFacadeAndBridge.groovy` is a MagicDraw macro for the shared team model. It doesn't import the
generated project (that would duplicate every class); it finds the classes the team model already has
(World, LootDropper, FloorDirector, the floor builders, IEnemyFactory, PickupFactory) and adds only the
`Facade` and `Bridge` packages, their classes, and the links to the existing classes.

1. Open the team class diagram so it is the active tab.
2. Containment tree: right-click the root model > Lock Elements for Edit Recursively.
3. Tools > Macros > Organize Macros > Create: language Groovy, file `tools/uml/AddFacadeAndBridge.groovy`, then Run.
4. Drag the two new frames into place and delete the old links it lists (World -> FloorDirector,
   LootDropper -> PickupFactory). Edit > Undo reverts the whole macro.
5. Commit Project (Ctrl+K).

If it can't find a class it stops without changing anything; add your model's name for it to
`ALIASES` at the top of the macro. Running it a second time does nothing.

## Adding State to the team's Teamwork Cloud project

`AddState.groovy` works the same way for the State pattern. It reuses the team model's `MonstroEnemy`
(if there are several, the one drawn on the open diagram) and adds:

- a `State` package next to `Facade`, with `BossPhase`, `IMonstroState` and the five concrete states
- on `MonstroEnemy`: the `State` composition, `EnrageAt`, `BelowEnrageHealth`, `Airborne`, `Phase`,
  `ChangeState`, `Act` and a «create» link to `MonstroWakingState`
- the "Monstro fight" state machine in a `Busenu diagramos` package next to `patterns`, with its own state machine diagram

`MoveStateMachine.groovy` moves it there in a model where an older version of the macro put it under `MonstroEnemy`.

It also gives the model's other (editable) copies of `MonstroEnemy` the same members, and every `Enemy`
`Airborne`, `Phase` and `#Act(...)`. The closing message lists every change.

Run it like the Facade/Bridge macro, with the class diagram that has the Facade frame as the active tab.
Edit > Undo (up to three times) reverts it, and running it again does nothing.

`AddFlyweight.groovy` adds the Flyweight pattern to the same model, after `AddState.groovy`:

- a `Flyweight` package with `TearSprite`, `TearSpriteFactory`, `Renderer` and `TearView`, drawn next to the State frame on `patterns`
- a `Prieš ir po diagramos` package with before/after class diagrams for State and Flyweight

It locks only what it adds to, and changes nothing if somebody else holds those locks or the package already exists.

`FixAbstractInterfaces.groovy` marks `ICanvas` and `IMonstroState` abstract. MagicDraw's validation draws a
red box around a classifier that has abstract operations but isn't abstract itself; both macros now set it.

`FixFacadeLinks.groovy` tidies a model the first version of that macro was run on: it turns
DungeonFacade's two builder associations into plain attributes (they were drawn on top of each other),
deletes the links the facade replaced (World -> FloorDirector / IFloorBuilder / builders / IEnemyFactory,
LootDropper -> PickupFactory), and removes lines drawn twice on the open diagram. It lists the changes
and asks before making them; run it the same way.
