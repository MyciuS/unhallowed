# Interpreter: commands in the developer console

The F6 console has a Console tab that accepts a small game command language. This
is a local in-game interpreter, not a system shell. It runs only in singleplayer
or on the co-op host. The existing cheat proxy and command history are reused.

## Grammar

```text
script     = expression (';' expression)*
expression = 'heal'
           | 'give' item
           | 'reveal_map'
           | 'toggle' ('god_mode' | 'one_shot')
           | 'undo'
           | 'redo'
           | 'repeat' integer '(' script ')'
```

Words are case-insensitive. Item names are `damage_up`, `tears_up`, `speed_up`,
`range_up`, `heart_container` and `glass_cannon`; the corresponding enum names
such as `DamageUp` also work. Whitespace around tokens is optional. A semicolon
separates expressions; empty expressions and trailing semicolons are errors.

Examples:

```text
give damage_up
heal; reveal_map
repeat 3 (give tears_up)
repeat 2 (give speed_up; heal); toggle god_mode
undo; redo
```

## Pattern participants

| Role | Implementation |
|---|---|
| Abstract expression | `IConsoleExpression`, with `Validate` and `Interpret` |
| Terminal expressions | `GiveItemExpression`, `HealExpression`, `RevealMapExpression`, `ToggleCheatExpression`, `HistoryExpression` |
| Nonterminal expressions | `SequenceExpression`, `RepeatExpression` |
| Context | `ConsoleContext`: CheatProxy, CommandHistory, optional local Player |
| Parser | `ConsoleParser`, recursive descent over the grammar |
| Client | `ConsoleInterpreter.Execute`, invoked by `DevConsole` or the demo |

For `repeat 3 (give damage_up); heal`, the parser creates:

```text
SequenceExpression
  RepeatExpression(3)
    GiveItemExpression(DamageUp)
  HealExpression
```

The parser builds nodes but does not execute operations. Interpretation gives
each node its meaning: a sequence evaluates children in order, a repeat evaluates
its body several times, and a terminal creates a fresh command or invokes history.
The nonterminal classes, rather than a string switch, perform that evaluation.

## Execution, limits and other patterns

`ConsoleInterpreter.Execute` first parses the complete input, checks the cheat lock,
then validates every expression for the current context before interpretation.
A script that needs a player fails validation before any world-only operation can
run. Invalid syntax, unknown arguments and limit violations also have no effects.

Input is limited to 512 characters, repetition counts to 1..20, nested repeats
to 8 levels, and expanded scripts to 100 operations. These limits keep nested
repetition from freezing the game thread. This is a bounded language without
arbitrary code execution.

- Command: every terminal evaluation constructs a new command. Repeating GiveItem
  therefore keeps separate undo snapshots. Undo/Redo act on one primitive operation
  at a time; a complete script is not one grouped command. Empty history is a no-op.
- Proxy: operations use the same CheatProxy as the console buttons. Locked scripts,
  including Undo/Redo, are rejected without changes to world or history.
- Decorator and Prototype: item commands still decorate stats and deep-copy loadouts
  for undo, preserving item order.
- Iterator: history display and map revelation keep their existing iterators.
- Composite and Template Method: attack code is unchanged.

Preflight validation does not make execution transactional: an unexpected runtime
failure after some operations have run does not automatically roll them back.
There is no `repeat forever`, networking command, file access or OS command syntax.

## Console UI

Open F6 and select Console. Type into the command field, then press Enter or click
Execute. Left/Right, Home/End, Backspace/Delete edit text; Up/Down recall up to 32
submitted lines and restore an unsent draft. The output log scrolls with the wheel.
The Cheats tab's Undo/Redo controls and Ctrl+Z/Ctrl+Y use the same command history.

While the Console tab is open, the local player sends neutral movement/shooting
input and cannot trigger the R restart shortcut by typing. The host simulation
continues running for remote players. This is input capture, not a game pause.
The Console tab is read-only with respect to remote worlds: a joined client has
no local World and receives an error if it tries to execute a script.

## Demonstration

```powershell
dotnet run -- --demo interpreter
dotnet run --project tests/InterpreterChecks/InterpreterChecks.csproj
```

The demo shows the expression tree, repeated commands, Undo/Redo, full-input
validation and a locked proxy. The tests cover grammar, bounds, evaluation order,
fresh commands, history, item decorators, context validation and input editing.
See `interpreter-class-diagram.mmd` for the UML relationships.

Presentation answer: "I defined a grammar for console commands. The parser creates
terminal and nonterminal expression objects, and Interpret evaluates the tree
against a context containing the player, cheat proxy and history. Command still
performs each action, while Interpreter defines the meaning of sequences and repeats."
