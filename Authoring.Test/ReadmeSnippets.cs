using Calcusystem.Authoring.Builders;
using Calcusystem.Authoring.Drafts;
using Calcusystem.Authoring.Enums;
using Calcusystem.Core.Either;
using Calcusystem.DimensionedExpression.Enums;
using Calcusystem.DimensionedExpression.Systems;
using Calcusystem.Measurement.Extensions;
using Calcusystem.Measurement.Primitives;
using Calcusystem.Measurement.Units;
using FluentAssertions;
using Xunit;

namespace Calcusystem.Authoring.Test;

/* The snippets printed in this assembly's READMEs, compiled. Documentation that no longer builds is worse than
   none, and prose alone cannot show that a shown `using` list is sufficient.

   The snippets stop at Build. Carrying one through to system.Calculate() would mean referencing
   Calcusystem.Analysis from here, and a test project references only the layers it covers. */
public class ReadmeSnippets
{
    [Fact]
    public void AssemblyReadmeUsingIt()
    {
        var draft = SystemDraft.Create("Newton's second law", "F = m·a");

        var m = draft.AddVariable("m", Dimensionality.Mass);
        m.Value = Mass.Kilogram.Quantity(2).WithUncertainty(1.0.Percent());
        var a = draft.AddVariable("a", Dimensionality.Length / (Dimensionality.Time * Dimensionality.Time));

        var f = draft.AddExpression(ExpressionDraftType.Product);
        f.OperandIds.Add(m.Id);
        f.OperandIds.Add(a.Id);

        foreach (var problem in draft.Validate())
        {
            problem.NodeId.Should().NotBeNull();
            problem.Message.Should().NotBeEmpty();
        }

        var system = draft.Build().Should().BeOfType<Succeeded<ExpressionSystem>>().Which.Value;
        system.Variables.Should().HaveCount(2);
    }

    [Fact]
    public void BuildersReadmeStartHere()
    {
        var bldr = ModelBuilder.Create("Rotor inertia", "I = ½·m·r²");

        var m = bldr.Variable("m", Mass.Kilogram.Quantity(2.4).WithUncertainty(0.5.Percent()));
        var r = bldr.Variable("r", Length.Meter.Quantity(0.12).WithUncertainty(0.4.Percent()));
        var limit = bldr.Variable("I_max", MomentOfInertia.KilogramMeterSquared.Quantity(0.02).WithoutUncertainty());

        var inertia = bldr.Product([bldr.Scalar(0.5), m, bldr.Power(r, 2)], name: "I");
        bldr.Compare(inertia, BinaryOperatorType.DefinitelyLessThan, limit, name: "motor can start it");

        var system = bldr.Build().ValueOrThrow();
        var value = system.Find("I")!.ComputeIfFullyDescribed();

        value!.KmsValue.Should().BeApproximately(0.01728, 1e-12);
        value.RelativeUncertainty.Should().BeApproximately(Math.Sqrt(0.005 * 0.005 + 0.008 * 0.008), 1e-12);
        system.FindRelationship("motor can start it").Should().NotBeNull();
    }

    [Fact]
    public void BuildersReadmeProblems()
    {
        var bldr = ModelBuilder.Create("a model");
        var length = bldr.Variable("L", Dimensionality.Length);
        var mass = bldr.Variable("m", Dimensionality.Mass);
        bldr.Sum([length, mass], name: "total");

        var messages = new List<string>();
        if (! bldr.Build().TryGetValue(out var system, out var failure)
            && failure is Failure<IReadOnlyList<DraftProblem>> stopped)
        {
            foreach (var problem in stopped.Detail) messages.Add(problem.Message);
        }

        system.Should().BeNull();
        messages.Should().ContainSingle().Which.Should().StartWith("Sum(L, m) 'total': ");
    }

    [Fact]
    public void DraftsReadmeStartHere()
    {
        var draft = SystemDraft.Create("a model", "");

        var m = draft.AddVariable("m", Dimensionality.Mass);
        var doubled = draft.AddExpression(ExpressionDraftType.Sum);
        doubled.OperandIds.Add(m.Id);
        doubled.OperandIds.Add(m.Id);

        var system = draft.Build().Should().BeOfType<Succeeded<ExpressionSystem>>().Which.Value;

        // The same operand twice is one variable in the built system: Add absorbs by identity.
        system.Variables.Should().ContainSingle();
        system.DerivedExpressions.Should().ContainSingle();
    }

    [Fact]
    public void DraftsReadmeFixedValues()
    {
        var draft = SystemDraft.Create("a model", "");

        var g = draft.AddConstant("g", Acceleration.MeterPerSecondSquared.Quantity(9.80665).WithoutUncertainty());
        var rho = draft.AddReferenceValue("ρ", Density.KgPerM3.Quantity(998).WithUncertainty(0.1.Percent()));
        var half = draft.AddScalar(0.5);

        var pressure = draft.AddExpression(ExpressionDraftType.Product);
        pressure.OperandIds.AddRange([half.Id, rho.Id, g.Id]);

        var system = draft.Build().Should().BeOfType<Succeeded<ExpressionSystem>>().Which.Value;

        system.Givens.Should().HaveCount(2);
        system.Variables.Should().BeEmpty();
    }
}
