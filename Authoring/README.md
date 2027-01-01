# Calcusystem.Authoring

Holds a system while someone is still building it, and turns it into an `ExpressionSystem` once it is coherent.

Depends on `DimensionedExpression`, `Measurement` and the [`moNet.Outcome`](https://www.nuget.org/packages/moNet.Outcome) package. Nothing depends on it — it sits beside `Serialization` and `Analysis`, not under them.

---

## Why a second model exists

An `ExpressionSystem` refuses to exist in a half-built state, deliberately. Operands are fixed at construction, a sum checks on the way in that its addends share a dimensionality, `Add` rejects a relationship whose sides have different dimensionalities, and a cycle is unconstructible. Those rules are what make the built graph safe to absorb eagerly, cache for the duration of a calculation, and walk without defending against rearrangement.

They are also exactly what an editor cannot honor between one keystroke and the next. A person building a model passes through every one of these:

| Mid-edit state | What the domain does |
| --- | --- |
| a sum with one mass and one length in it | `SumExpression` throws on construction |
| an exponential whose argument is not yet dimensionless | `ExponentialExpression` throws |
| a √ over an odd exponent | `SqrtExpression` throws |
| a value typed in before its variable's dimensionality is corrected | `Variable.Value` throws |
| a variable with no dimensionality yet | unrepresentable — both constructors require one |
| a comparison across two dimensionalities | `ExpressionSystem.Add` throws |
| two nodes briefly pointing at each other | the graph walks refuse it |
| a node with no kind chosen yet | unrepresentable — there is no such type |
| a variable not yet named, or a name half typed | `Variable` throws `InvalidNameException` |
| two nodes briefly given one name | `ExpressionSystem.Add` throws `DuplicateNameException` |
| a constant whose value still has an uncertainty typed beside it | `Constant` throws `InvalidFixedValueException` |
| a constant or a scalar with no value yet | unrepresentable — a fixed value is built with its value |

So the flexibility goes in a separate model rather than into the domain types. **A `SystemDraft` is freely invalid; building is where the rules apply.** This is the same resolution `project-plan.md` records for tolerant deserialization — *"invalid state is unrepresentable is the right rule for the domain types, but intake is exactly the boundary where invalid state arrives, so the flexibility belongs in the mode, not in the types"* — applied to authoring instead of loading.

---

## Using it

**To write a model in C#, use [`ModelBuilder`](Builders/README.md).** It takes names and operands, never ids, and builds through a draft, so it reports mistakes the same way.

**To edit a model, as a front-end does, use a `SystemDraft`:**

```csharp
using Calcusystem.Authoring.Drafts;
using Calcusystem.Authoring.Enums;

var draft = SystemDraft.Create("Newton's second law", "F = m·a");

var m = draft.AddVariable("m", Dimensionality.Mass);
m.Value = Mass.Kilogram.Quantity(2).WithUncertainty(1.0.Percent());
var a = draft.AddVariable("a", Dimensionality.Length / (Dimensionality.Time * Dimensionality.Time));

var f = draft.AddExpression(ExpressionDraftType.Product);
f.OperandIds.Add(m.Id);
f.OperandIds.Add(a.Id);

foreach (var problem in draft.Validate())
    Console.WriteLine($"{problem.NodeId}: {problem.Message}");

// Either the system, or a failure whose detail is the problems that stopped it.
var built = draft.Build();
```

What comes back is an `ExpressionSystem` like any other, so `Calcusystem.Analysis` takes it from there — `system.Flatten()`, `system.Decompose()`, `system.Calculate()`.

---

## What makes it fit a web front-end

**Nothing throws for a modelling mistake.** Problems come back as data — a `DraftProblem` carrying a `Kind`, a `Message`, and the `NodeId` at fault, so an editor can highlight the node rather than show a stack trace. A `Kind` means the client branches without matching on message text.

**How a value was written is kept beside what it is.** `ExpressionDraft.ValueUnit` holds the symbol of the unit a number was typed in. The quantity itself is the KMS `Value` and nothing is computed from the symbol — it is there so reopening a draft shows `8.0 MPa` rather than `8000000 Pa`, which is the same quantity and not the same thing to look at. It does not survive the build, because the built system normalizes to KMS and keeps no reading preference.

**Ids exist before validity.** A node gets its id the moment it is created, before it is typed, let alone correct. A front-end has something to reference immediately.

**That id carries through the build.** The built `Variable` has the id its draft had, so references held outside the draft survive. This is why `Build` makes every node, and the system itself, from a snapshot — the snapshot path already preserves ids, because that is what deserialization needs.

**Everything is referenced by id, not by object.** `Analysis`'s `overrides` is keyed by `Variable` *instance* on purpose, so a caller must have the variable in hand. A browser only ever has strings, so this assembly is where id-to-node resolution belongs.

**A draft is a document, not a session.** It holds no connection to a built system and nothing is computed from it, so the client can own it and post it when it wants an answer. The server needs no draft store.

Its wire shape lives in `Calcusystem.Serialization` with every other format decision — `Dtos.SystemDraft` and `Mappers/DraftMapper`, with every field optional, because a draft answers *what has been supplied so far* where a snapshot answers *what data defines this node*. `Calcusystem.Api` posts one to get problems, a built system, a decomposition or a calculation.

---

## Building: two passes, and one of them asks the domain

The domain cannot be asked about a node until the node can be constructed at all, so `Build` works in two stages.

**Shape**, checked here: a kind chosen, a name where one is needed, operand slots filled, the right number of them, every reference resolvable, no cycles, no id or name claimed twice. These are the questions that must be answered before a constructor can even be called.

**Rules**, asked of the domain: each node is constructed in dependency order and whatever the domain refuses is relayed as a `DomainRule` problem carrying its exception message.

**The second pass deliberately does not restate the domain's rules.** A draft validator holding its own copy of "addends must agree" is two things answering one question, which is the shape of three bugs this codebase has already fixed. Here the domain stays the only place a rule is written, so a rule added to a constructor shows up in authoring for free.

**Names are the one rule reported under this layer's own kinds and still not restated.** A missing, invalid or duplicate name is `NameMissing`, `NameInvalid` or `DuplicateName`, so an editor can branch on it. What makes a name valid is asked of the domain's `NodeName.Problem`, and the message is its answer.

**A relationship's sides are asked about before there is a system to add it to.** `RelationshipRule.Problem` is the domain's answer, so a mismatch is reported beside every other problem, and `ExpressionSystem.Add` refuses by the same rule.

**Fixed values follow names.** A constant, a reference value or a scalar with no value is `ValueMissing`, a shape checked here. Which value each kind accepts is asked of the domain's `FixedValueRule.Problem` and reported as `FixedValueInvalid` with its message, so the rule that a constant has no uncertainty is written once. A constant and a reference value must also declare a dimensionality, as a variable must, and a value that disagrees with it is `FixedValueInvalid` too: on the wire a value with no dimensionality reads as dimensionless, and building that silently would be the guess a draft refuses to make.

This leans on every expression type settling its dimensional rules **at construction**, which is the assembly-wide rule in `DimensionedExpression` — validation happens once, where the operand arrives. A type that deferred one to a later read would pass the second pass here and refuse afterwards, with no node named. `SqrtExpression` was the one exception when this assembly was written, and was fixed rather than worked around.

### Dependency order, and what is left over

Construction runs in repeated passes: build anything whose operands are already built, until a pass achieves nothing. What remains when progress stops is exactly what could not be ordered, and it is one of two things:

- **above something that failed** — stays silent, because one cause should give one problem rather than a cascade up every node above it;
- **circular** — reported, since nothing else explains the wait.

The two are told apart by spreading a mark from the failures through the leftovers; whatever is left unmarked is the cycle. One mechanism serves both, and neither needs the ordering itself, which is why there is no topological sort here.

### `Validate` reads the problems off a `Build`

So the two cannot disagree about whether a draft is valid. Had `Validate` been written separately it would be a second answer to one question, and the interesting failure is the one where it says a draft is fine and the build then throws.

`Build` answers with an `Outcome<ExpressionSystem>` from the `moNet.Outcome` package (namespace `MoNet`). A failure carries **every** problem, as a `Failure<IReadOnlyList<DraftProblem>>` — one message naming the first would be useless to an editor that has to mark them all. `Validate` recovers that list; a caller that only wants to know whether it worked reads `DidFail` and never sees it.

---

## Scope boundaries

**What belongs here:** holding a system under construction, writing one in C#, reporting what stands between it and a built one, and building it.

**What does NOT belong here:**

- The expression graph, operators, and `ExpressionSystem` → `DimensionedExpression`
- Dimensional algebra and uncertainty → `Measurement`
- Degrees of freedom, decomposition, calculating → `Calcusystem.Analysis`
- Wire formats, including a draft's own → `Calcusystem.Serialization` (`Dtos.SystemDraft`, `Mappers/DraftMapper`)
- HTTP, status codes, and what a browser is served → `Calcusystem.Api`
- Restating a domain rule. If a constructor enforces it, relay the refusal instead.

---

## Next

- **`FromSystem`**, to open a built system for editing. Needed the moment a saved model can be reopened.
- **Editing in place**: nothing yet reorders an operand list, and `Remove` leaves references dangling on purpose. What else an editor needs is better learned from the editor than guessed at here.
