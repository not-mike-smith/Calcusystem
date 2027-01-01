# Calcusystem.Authoring.Drafts

A system under construction, and what stands between it and a built one.

## What's here

| Type | Kind | Role |
| --- | --- | --- |
| `SystemDraft` | sealed class | The mutable root. Holds the nodes, reports problems, builds the system. |
| `ExpressionDraft` | sealed class | One expression node being built. Every field optional. |
| `RelationshipDraft` | sealed class | One relationship being built. Every field optional. |
| `DraftProblem` | sealed record | One reason the draft cannot be built, naming the node at fault. |

## Start here

```csharp
using Calcusystem.Authoring.Drafts;
using Calcusystem.Authoring.Enums;

var draft = SystemDraft.Create("a model", "");

var m = draft.AddVariable("m", Dimensionality.Mass);
var doubled = draft.AddExpression(ExpressionDraftType.Sum);
doubled.OperandIds.Add(m.Id);
doubled.OperandIds.Add(m.Id);

var built = draft.Build();   // Outcome<ExpressionSystem>
```

Fixed values have adders of their own, which set what each kind reads:

```csharp
var g = draft.AddConstant("g", Acceleration.MeterPerSecondSquared.Quantity(9.80665).WithoutUncertainty());
var rho = draft.AddReferenceValue("ρ", Density.KgPerM3.Quantity(998).WithUncertainty(0.1.Percent()));
var half = draft.AddScalar(0.5);

var pressure = draft.AddExpression(ExpressionDraftType.Product);
pressure.OperandIds.AddRange([half.Id, rho.Id, g.Id]);
```

Nodes are only ever created through `SystemDraft`'s `Add…` methods — the two draft types have internal
constructors, so a node cannot exist outside the draft holding it.

## Guarantees

- **No member throws because a model is wrong.** Every complaint is a `DraftProblem`. A draft can be left in
  any state an editor can reach, including untyped nodes, empty operand slots and transient cycles.
- **`Validate()` and `Build()` never disagree.** The first reads its answer off the second.
- **An id is fixed when a node is created and survives the build.** The built expression has the id its draft
  had, so references held elsewhere stay good.
- **A problem names its node.** `DraftProblem.NodeId` is null only for a problem about the draft as a whole.
- **Building reads the draft and nothing else.** No ambient state, no connection to a previously built system.
- **A build reports every problem at once**, including a relationship whose sides have different
  dimensionalities.
- **One cause gives one problem.** A node above a failed one is not reported as well, and neither is a node that
  only depends on a cycle.
- **A reused id keeps every node.** Adding a node with an id the draft already holds keeps both, and the build
  reports `DuplicateId` once for that id. Nothing vanishes because something else was added.
- **A name is held normalized, and found by `ByName` and `RelationshipByName`.** Lookup compares after
  normalization and case-sensitively.
- **Names are unique across expressions and relationships.** Each node whose name another node has is reported
  as `DuplicateName`. A variable with no name is `NameMissing`; a name the domain's rule refuses is
  `NameInvalid`.
- **A fixed value builds into its own kind, never into a variable.** A `Constant` or `ReferenceValue` draft
  becomes a node in the system's `Givens`; a `Scalar` draft becomes a `Scalar`. None is in `Variables`.
- **A fixed value's kind is never switched.** A constant with uncertainty, a reference value without, and a
  scalar with uncertainty or a dimension are each reported as `FixedValueInvalid`. One with no value is
  `ValueMissing`.
- **A leaf ignores `OperandIds`.** Operands left over from another kind, even an empty slot or a reference to
  nothing, do not stop a variable or a fixed value building.
- **A relationship's solving role is never ignored.** An equality must state one; any other kind may state only
  `Requirement`, and stating anything else is a `RoleNotAllowed` problem.

## Surprises

- **`Remove` leaves references to the removed node in place**, and they come back as
  `ReferenceNotFound`. Scrubbing them would silently discard structure the author built. Where an id is reused,
  `Remove` removes every node with it.
- **Where an id is reused, `Expression(id)` and `Relationship(id)` return the first node added with it.** Two
  expressions sharing an id are not built at all, because an operand naming that id could mean either.
- **Null and the empty string both mean no name.** An emptied input field is not an invalid name. A name of
  only whitespace is one.
- **A node with a duplicate name is still built**, unlike one with a duplicate id. Operands refer to ids, so
  the nodes above it are still checked and report their own problems in the same build.
- **Where a name is reused, `ByName` returns the first node added with it**, as `Expression(id)` does.
- **Changing a node's `Type` does not clear the fields that no longer apply.** A variable's `Dimensionality`
  survives being flipped to a product and back. Fields that do not apply to the current kind are ignored, not cleared.
- **`OperandIds` accepts nulls**, which is how an opened-but-unfilled slot is represented. It is a plain
  `List<string?>` and order matters where the kind cares — a quotient divides the first by the second.
- **A `DomainRule` problem's message comes from the domain's exception**, not from this assembly. The wording
  belongs to whichever constructor refused.
- **An empty draft builds successfully**, into a system with nothing in it. Nothing is missing, so nothing is
  wrong.
- **A variable with no dimensionality is a problem, not a default.** There is no dimensionless fallback, because
  guessing one would silently build a different model than the one intended. The same holds for a constant
  and a reference value, though their value has a dimensionality of its own: `AddConstant` and
  `AddReferenceValue` declare the value's, and a node made with `AddExpression` must be given one.
- **A scalar's name is ignored, not refused.** So are its `Dimensionality` and `Provenance`. The name is not
  counted as a duplicate, is not checked, and `ByName` does not find the scalar by it.
- **A variable may be left without a value; a fixed value may not.**
- **`ValueUnit` records how a value was written, and decides nothing.** `Value` is the quantity, in KMS like
  everywhere else. The symbol exists so an editor can reopen a draft showing the number someone typed instead
  of the same quantity in base units; it is not carried into the built system, and a symbol naming no unit is
  a reading that cannot be honored rather than a reason the model is wrong.

## What does not belong here

- `ExpressionDraftType` and `DraftProblemKind`, the enums → `Enums/`
- Anything that evaluates, counts or solves → `Calcusystem.Analysis`
- A wire shape for a draft → `Calcusystem.Serialization.Dtos` (`SystemDraft`), mapped by
  `Serialization.Mappers.DraftMapper`

## Related

`Builders/` (`ModelBuilder`, for writing a model in C#) · `Enums/` · `Calcusystem.DimensionedExpression.Systems` (`ExpressionSystem`, what a draft builds).

See the [assembly README](../README.md) for why a second mutable model exists at all, and for how the two
build passes divide the work with the domain.
