# Calcusystem.Authoring.Builders

Building a model in C#: a typed layer over `SystemDraft` that works with names and never shows an id.

## What's here

| Type | Kind | Role |
| --- | --- | --- |
| `ModelBuilder` | sealed class | One method for each kind of expression, `Power`, three methods for relationships, and `Build`. |
| `ExpressionHandle` | sealed class | What an expression method returns. Pass it as an operand to the same builder. |
| `BuildResultExtensions` | static class | `ValueOrThrow()`, for a caller that wants an exception and not a failure. |
| `ModelBuildException` | sealed exception | What it throws. Its message lists every problem, and `Problems` holds them. |

## Start here

```csharp
using Calcusystem.Authoring.Builders;
using Calcusystem.DimensionedExpression.Enums;
using Calcusystem.Measurement.Extensions;
using Calcusystem.Measurement.Units;

var bldr = ModelBuilder.Create("Rotor inertia", "I = ½·m·r²");

var m = bldr.Variable("m", Mass.Kilogram.Quantity(2.4).WithUncertainty(0.5.Percent()));
var r = bldr.Variable("r", Length.Meter.Quantity(0.12).WithUncertainty(0.4.Percent()));
var limit = bldr.Variable("I_max", MomentOfInertia.KilogramMeterSquared.Quantity(0.02).WithoutUncertainty());

var inertia = bldr.Product([bldr.Scalar(0.5), m, bldr.Power(r, 2)], name: "I");
bldr.Compare(inertia, BinaryOperatorType.DefinitelyLessThan, limit, name: "motor can start it");

var system = bldr.Build().ValueOrThrow();
var value = system.Find("I")!.ComputeIfFullyDescribed();   // 0.01728 kg·m² ± 0.94 %
```

To read the problems without an exception:

```csharp
if (! bldr.Build().TryGetValue(out var system, out var failure)
    && failure is Failure<IReadOnlyList<DraftProblem>> stopped)
{
    foreach (var problem in stopped.Detail) Console.WriteLine(problem.Message);
    // Sum(L, m) 'total': SumExpression addends must all have same …
}
```

## Which relationship method

| Method | For |
| --- | --- |
| `Equality` | Two sides that are equal. The only kind that can determine a value, so it asks for a `SolvingRole`. |
| `Compare` | Any other named kind, such as `DefinitelyLessThan`. Always a requirement. |
| `SimpleComparison` | One comparison between two landmarks that no named kind covers. Always a requirement. |

## Guarantees

- **A modelling mistake never throws.** `Build` reports every mistake at once, as `SystemDraft.Build` does.
- **A programming mistake throws where it is made**, and adds nothing to the model: a null argument, a handle from
  another builder, an undefined enum value, or an exponent of 0 or 1.
- **Each problem's message starts with the node it is about:** its kind, its operands, and its name if it has one.
- **The builder can be used again after a build.** Each build makes a new system, and changes to one do not reach
  another.

## Surprises

- **A handle has no value and no dimensionality.** The expression does not exist until the model is built. Find it by
  name in the built system. An expression with no name cannot be found that way.
- **An empty name is a modelling mistake, and a null one a programming mistake,** where a name is required.
- **`Product([r, r])` treats its two factors as independent,** which understates the uncertainty of a square. Use
  `Power(r, 2)`, which correlates `r` with itself and with nothing else in the product around it.
- **`Quotient` takes no correlation,** though a `QuotientExpression` has one. It is always uncorrelated here.
- **`Constant` takes a `Quantity`, not a `Measurand`,** because a constant has no uncertainty. A value with uncertainty
  is a `ReferenceValue`.
- **A relationship method returns nothing.** No method takes a relationship as an operand. Find it in the built system
  with `FindRelationship`.
- **`DraftProblem.NodeId` still holds an id,** which means nothing to a caller here. Read the message.

## What does not belong here

- Checking a model. The draft checks its shape and the domain its rules; the builder only says which node a problem is
  about.
- Editing a model, or holding one that is half typed → `Drafts/`

## Related

`Drafts/` (`SystemDraft`, what this builds on) · `Calcusystem.DimensionedExpression.Systems` (`ExpressionSystem`, what
it makes) · [`OPERATORS.md`](../../DimensionedExpression/BinaryOperators/OPERATORS.md) (what each `BinaryOperatorType`
asserts).

See the [assembly README](../README.md) for why a model is built through a draft.
