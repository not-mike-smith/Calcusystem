using System.Reflection;
using Calcusystem.Authoring.Builders;
using Calcusystem.Authoring.Drafts;
using Calcusystem.Authoring.Enums;
using Calcusystem.Core.Either;
using Calcusystem.Core.Enums;
using Calcusystem.DimensionedExpression.BinaryOperators;
using Calcusystem.DimensionedExpression.Enums;
using Calcusystem.DimensionedExpression.Expressions;
using Calcusystem.DimensionedExpression.Interfaces;
using Calcusystem.DimensionedExpression.Provenance;
using Calcusystem.DimensionedExpression.Systems;
using Calcusystem.Measurement.Enums;
using Calcusystem.Measurement.Extensions;
using Calcusystem.Measurement.Primitives;
using Calcusystem.Measurement.Units;
using FluentAssertions;
using Xunit;

namespace Calcusystem.Authoring.Test;

/* Spec A §4.3: building a model in C# through the model builder. */
public class ModelBuilderTests
{
    private static readonly ComparisonRule _ceilingBelowNominal =
        new(Landmark.UpperBound, MustBe.LessThan, Landmark.Nominal);

    private static ModelBuilder NewBuilder() => ModelBuilder.Create("a model");

    private static Measurand Kilograms(double value) => Mass.Kilogram.Quantity(value).WithUncertainty(1.0.Percent());

    private static Measurand Meters(double value) => Length.Meter.Quantity(value).WithUncertainty(1.0.Percent());

    private static Measurand Number(double value) =>
        new Quantity(value, Dimensionality.Dimensionless).WithUncertainty(1.0.Percent());

    private static Measurand ValueOf(ExpressionSystem system, string name) =>
        system.Find(name)!.ComputeIfFullyDescribed()!;

    private static IReadOnlyList<DraftProblem> Problems(ModelBuilder bldr) =>
        bldr.Build().Should().BeOfType<Failed<ExpressionSystem>>()
            .Which.Failure.Should().BeOfType<Failure<IReadOnlyList<DraftProblem>>>()
            .Which.Detail;

    // ── Leaves ───────────────────────────────────────────────────────────────

    [Fact]
    public void TheSystemHasTheBuildersNameAndDescription()
    {
        var system = ModelBuilder.Create("Newton's second law", "F = m·a").Build().ValueOrThrow();

        system.Name.Should().Be("Newton's second law");
        system.Description.Should().Be("F = m·a");
    }

    [Fact]
    public void EachKindOfLeafBuildsWithWhatItWasGiven()
    {
        var bldr = NewBuilder();
        var scale = ProvenanceFactory.Measured("scale 1");
        var standard = ProvenanceFactory.Reference("CGPM 1901");
        var table = ProvenanceFactory.Reference("CODATA 2018");

        bldr.Variable("m", Kilograms(2), scale);
        bldr.Variable("x", Dimensionality.Length, scale);
        bldr.Constant("g", Acceleration.MeterPerSecondSquared.Quantity(9.80665), standard);
        bldr.ReferenceValue("ρ", Density.KgPerM3.Quantity(998).WithUncertainty(0.1.Percent()), table);
        bldr.Scalar(0.5);

        var system = bldr.Build().ValueOrThrow();

        var m = system.Find("m").Should().BeOfType<Variable>().Which;
        m.Value!.KmsValue.Should().Be(2);
        m.Value.RelativeUncertainty.Should().BeApproximately(0.01, 1e-12);
        m.Provenance.Should().NotBeNull();

        var x = system.Find("x").Should().BeOfType<Variable>().Which;
        x.Value.Should().BeNull();
        x.Dimensionality.Should().Be(Dimensionality.Length);
        x.Provenance.Should().NotBeNull();

        var g = system.Find("g").Should().BeOfType<Constant>().Which;
        g.Value.KmsValue.Should().Be(9.80665);
        g.Provenance.Should().NotBeNull();

        var rho = system.Find("ρ").Should().BeOfType<ReferenceValue>().Which;
        rho.Value.KmsValue.Should().Be(998);
        rho.Provenance.Should().NotBeNull();

        system.GetAllExpressions().OfType<Scalar>().Should().ContainSingle().Which.Value.KmsValue.Should().Be(0.5);
    }

    // ── Computed nodes ───────────────────────────────────────────────────────

    [Fact]
    public void EachKindOfComputedNodeBuildsAndComputes()
    {
        var bldr = NewBuilder();
        var a = bldr.Variable("a", Number(6));
        var b = bldr.Variable("b", Number(4));

        bldr.Sum([a, b], name: "sum");
        bldr.Product([a, b], name: "product");
        bldr.Quotient(a, b, name: "quotient");
        bldr.Negated(b, name: "negated");
        bldr.Reciprocal(b, name: "reciprocal");
        bldr.Sqrt(b, name: "sqrt");
        bldr.Exponential(b, name: "exponential");
        bldr.NaturalLog(b, name: "log");

        var system = bldr.Build().ValueOrThrow();

        ValueOf(system, "sum").KmsValue.Should().BeApproximately(10, 1e-12);
        ValueOf(system, "product").KmsValue.Should().BeApproximately(24, 1e-12);
        ValueOf(system, "quotient").KmsValue.Should().BeApproximately(1.5, 1e-12);
        ValueOf(system, "negated").KmsValue.Should().BeApproximately(-4, 1e-12);
        ValueOf(system, "reciprocal").KmsValue.Should().BeApproximately(0.25, 1e-12);
        ValueOf(system, "sqrt").KmsValue.Should().BeApproximately(2, 1e-12);
        ValueOf(system, "exponential").KmsValue.Should().BeApproximately(Math.Exp(4), 1e-9);
        ValueOf(system, "log").KmsValue.Should().BeApproximately(Math.Log(4), 1e-12);
    }

    [Fact]
    public void AComputedNodeNeedsNoName()
    {
        var bldr = NewBuilder();
        var m = bldr.Variable("m", Kilograms(2));
        bldr.Negated(bldr.Sum([m, m]));

        bldr.Build().ValueOrThrow().DerivedExpressions.Should().HaveCount(2).And.OnlyContain(e => e.Name == null);
    }

    [Fact]
    public void ASumAndAProductTakeACorrelation()
    {
        var bldr = NewBuilder();
        var a = bldr.Variable("a", Number(4));
        var b = bldr.Variable("b", Number(4));

        bldr.Sum([a, b], name: "sum");
        bldr.Product([a, b], name: "product");
        bldr.Sum([a, b], name: "sumᶜ", correlation: UncertaintyCorrelation.Correlated);
        bldr.Product([a, b], name: "productᶜ", correlation: UncertaintyCorrelation.Correlated);

        var system = bldr.Build().ValueOrThrow();

        ValueOf(system, "sum").RelativeUncertainty.Should().BeApproximately(0.01 / Math.Sqrt(2), 1e-12);
        ValueOf(system, "sumᶜ").RelativeUncertainty.Should().BeApproximately(0.01, 1e-12);
        ValueOf(system, "product").RelativeUncertainty.Should().BeApproximately(0.01 * Math.Sqrt(2), 1e-12);
        ValueOf(system, "productᶜ").RelativeUncertainty.Should().BeApproximately(0.02, 1e-12);
    }

    /* A kind added to the draft and not to the builder could not be written in C# at all. */
    [Fact]
    public void EveryKindOfExpressionHasAMethodNamedForIt()
    {
        var methods = typeof(ModelBuilder).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.ReturnType == typeof(ExpressionHandle))
            .Select(method => method.Name);

        methods.Should().Contain(Enum.GetNames<ExpressionDraftType>());
    }

    /* Spec A acceptance 7, for the builder. */
    [Fact]
    public void NoMethodTakesAnId()
    {
        typeof(ModelBuilder).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .SelectMany(method => method.GetParameters())
            .Should().NotContain(parameter => parameter.Name!.EndsWith("id", StringComparison.OrdinalIgnoreCase));
    }

    // ── Power ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(2, 16, 0.02)]
    [InlineData(3, 64, 0.03)]
    [InlineData(-1, 0.25, 0.01)]
    [InlineData(-2, 0.0625, 0.02)]
    public void APowerMultipliesTheRelativeUncertaintyByItsExponent(int exponent, double value, double relative)
    {
        var bldr = NewBuilder();
        bldr.Power(bldr.Variable("x", Meters(4)), exponent, name: "p");

        var system = bldr.Build().ValueOrThrow();
        var p = ValueOf(system, "p");

        p.KmsValue.Should().BeApproximately(value, 1e-12);
        p.RelativeUncertainty.Should().BeApproximately(relative, 1e-12);
        system.Find("p")!.Dimensionality.Should().Be(
            Enumerable.Repeat(Dimensionality.Length, Math.Abs(exponent))
                .Aggregate(Dimensionality.Dimensionless, (d, l) => exponent > 0 ? d * l : d / l));
    }

    /* Spec A acceptance 6: the shape of I = ½·m·r², where r is correlated with itself and not with m. One flat
       product reaches only √3 % or 3 %. */
    [Fact]
    public void APowerInsideAProductMatchesTheHandGatheredForm()
    {
        var bldr = NewBuilder();
        var m = bldr.Variable("m", Kilograms(2));
        var r = bldr.Variable("r", Meters(3));
        bldr.Product([m, bldr.Power(r, 2)], name: "with power");
        bldr.Product([m, bldr.Product([r, r], correlation: UncertaintyCorrelation.Correlated)], name: "by hand");

        var system = bldr.Build().ValueOrThrow();
        var withPower = ValueOf(system, "with power");

        withPower.KmsValue.Should().BeApproximately(18, 1e-12);
        withPower.RelativeUncertainty.Should().BeApproximately(Math.Sqrt(5) / 100, 1e-12);
        withPower.RelativeUncertainty.Should().Be(ValueOf(system, "by hand").RelativeUncertainty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(int.MinValue)]
    public void AnExponentAPowerDoesNotTakeThrowsAndAddsNothing(int exponent)
    {
        var bldr = NewBuilder();
        var x = bldr.Variable("x", Meters(4));

        FluentActions.Invoking(() => bldr.Power(x, exponent)).Should().Throw<ArgumentOutOfRangeException>();
        bldr.Build().ValueOrThrow().DerivedExpressions.Should().BeEmpty();
    }

    // ── Relationships ────────────────────────────────────────────────────────

    [Fact]
    public void AnEqualityBuildsWithItsAgreementAndRole()
    {
        var bldr = NewBuilder();
        var (a, b) = (bldr.Variable("a", Meters(1)), bldr.Variable("b", Meters(2)));
        bldr.Equality(
            a, b, AgreementRule.Mutual, SolvingRole.Coherence, "two routes", "computed and timed",
            ProvenanceFactory.Reference("a book"));

        var system = bldr.Build().ValueOrThrow();
        var equality = system.FindRelationship("two routes").Should().BeOfType<EqualityOperator>().Which;

        equality.Lhs.Should().BeSameAs(system.Find("a"));
        equality.Rhs.Should().BeSameAs(system.Find("b"));
        equality.Agreement.Should().Be(AgreementRule.Mutual);
        equality.SolvingRole.Should().Be(SolvingRole.Coherence);
        equality.Description.Should().Be("computed and timed");
        equality.Provenance.Should().NotBeNull();
    }

    [Fact]
    public void ASimpleComparisonBuildsWithItsRule()
    {
        var bldr = NewBuilder();
        var (a, b) = (bldr.Variable("a", Meters(1)), bldr.Variable("b", Meters(2)));
        bldr.SimpleComparison(a, b, _ceilingBelowNominal, "limit", "why", ProvenanceFactory.Design("rev C"));

        var system = bldr.Build().ValueOrThrow();
        var comparison = system.FindRelationship("limit").Should().BeOfType<SimpleComparison>().Which;

        comparison.Lhs.Should().BeSameAs(system.Find("a"));
        comparison.GetSnapshot().Rule.Should().Be(_ceilingBelowNominal);
        comparison.Description.Should().Be("why");
        comparison.Provenance.Should().NotBeNull();
    }

    public static TheoryData<BinaryOperatorType> ComparedKinds =>
        [.. Enum.GetValues<BinaryOperatorType>()
            .Except([BinaryOperatorType.Equality, BinaryOperatorType.SimpleComparison])];

    [Theory]
    [MemberData(nameof(ComparedKinds))]
    public void CompareBuildsEveryOtherKindAsARequirement(BinaryOperatorType type)
    {
        var bldr = NewBuilder();
        var (a, b) = (bldr.Variable("a", Meters(1)), bldr.Variable("b", Meters(2)));
        bldr.Compare(a, type, b, "limit", "why", ProvenanceFactory.Design("rev C"));

        var system = bldr.Build().ValueOrThrow();
        var op = system.FindRelationship("limit")!;

        op.GetSnapshot().Type.Should().Be(type);
        op.SolvingRole.Should().Be(SolvingRole.Requirement);
        op.Lhs.Should().BeSameAs(system.Find("a"));
        op.Rhs.Should().BeSameAs(system.Find("b"));
        op.Description.Should().Be("why");
        op.Provenance.Should().NotBeNull();
    }

    [Theory]
    [InlineData(BinaryOperatorType.Equality)]
    [InlineData(BinaryOperatorType.SimpleComparison)]
    public void CompareRefusesAKindThatNeedsMore(BinaryOperatorType type)
    {
        var bldr = NewBuilder();
        var a = bldr.Variable("a", Meters(1));

        FluentActions.Invoking(() => bldr.Compare(a, type, a)).Should().Throw<ArgumentException>()
            .WithMessage($"*{type}*");
        bldr.Build().ValueOrThrow().Relationships.Should().BeEmpty();
    }

    // ── Modeling mistakes ───────────────────────────────────────────────────

    /* Spec A acceptance 2. */
    [Fact]
    public void SeveralMistakesAreAllReportedByOneBuild()
    {
        var bldr = NewBuilder();
        var length = bldr.Variable("L", Meters(1));
        var mass = bldr.Variable("m", Kilograms(1));
        bldr.Variable("", Meters(1));
        bldr.Variable(" x", Meters(1));
        bldr.ReferenceValue("exact", Length.Meter.Quantity(1).WithoutUncertainty());
        bldr.Sum([length, mass]);
        bldr.Product([]);
        bldr.Negated(length, name: "L");
        bldr.Compare(length, BinaryOperatorType.DefinitelyLessThan, mass);

        Problems(bldr).Select(p => p.Kind).Should().BeEquivalentTo(
        [
            DraftProblemKind.NameMissing,
            DraftProblemKind.NameInvalid,
            DraftProblemKind.FixedValueInvalid,
            DraftProblemKind.DomainRule, // the sum
            DraftProblemKind.DomainRule, // the comparison
            DraftProblemKind.OperandCountWrong,
            DraftProblemKind.DuplicateName,
            DraftProblemKind.DuplicateName,
        ]);
    }

    /* S4-1. Without the description the author would have only an id they never saw. */
    [Fact]
    public void AProblemSaysWhichNodeItIsAbout()
    {
        var bldr = NewBuilder();
        var length = bldr.Variable("L", Meters(1));
        var mass = bldr.Variable("m", Kilograms(1));
        bldr.Sum([length, bldr.Power(mass, 2)]);
        bldr.Sum([length, bldr.Scalar(2)], name: "total");
        bldr.Variable("", Meters(1));

        Problems(bldr).Select(p => p.Message).Should()
            .Contain(m => m.StartsWith("Sum(L, Power(m, 2)): "))
            .And.Contain(m => m.StartsWith("Sum(L, 2) 'total': "))
            .And.Contain(m => m.StartsWith("Variable: "));
    }

    [Fact]
    public void NodesSharingANameAreToldApart()
    {
        var bldr = NewBuilder();
        var x = bldr.Variable("x", Meters(1));
        bldr.Negated(x, name: "x");

        Problems(bldr).Select(p => p.Message).Should()
            .Contain(m => m.StartsWith("Variable 'x': "))
            .And.Contain(m => m.StartsWith("Negated(x) 'x': "));
    }

    [Fact]
    public void NoMessageShowsAnId()
    {
        var bldr = NewBuilder();
        var length = bldr.Variable("L", Meters(1));
        var mass = bldr.Variable("m", Kilograms(1));
        bldr.Compare(length, BinaryOperatorType.DefinitelyLessThan, mass, name: "limit");

        var problem = Problems(bldr).Should().ContainSingle().Which;

        problem.Message.Should()
            .StartWith("DefinitelyLessThan(L, m) 'limit': Relationship DefinitelyLessThan(L, m) 'limit' compares")
            .And.NotContain(problem.NodeId!);
    }

    /* Written out in full, each level would name the one below it twice: 2⁶⁰ names for the last. */
    [Fact]
    public void ADescriptionDoesNotGrowWithTheDepthOfTheTree()
    {
        var bldr = NewBuilder();
        var node = bldr.Variable("x", Meters(1));
        for (var i = 0; i < 60; i++) node = bldr.Sum([node, node]);

        node.ToString().Length.Should().BeLessThan(100);
    }

    /* A power is built as a product, which is not what the author wrote. */
    [Theory]
    [InlineData(2)]
    [InlineData(-2)]
    public void APowerTooLongToShowIsStillCalledAPower(int exponent)
    {
        var bldr = NewBuilder();
        var x = bldr.Variable(new string('x', 70), Meters(1));

        bldr.Power(x, exponent).ToString().Should().Be("Power(…)");
    }

    [Fact]
    public void TheBuilderCanBeUsedAgainAfterABuild()
    {
        var bldr = NewBuilder();
        bldr.Variable("a", Meters(1));
        bldr.Variable("b", Meters(2));

        var first = bldr.Build().ValueOrThrow();
        bldr.Variable("c", Meters(3));
        var second = bldr.Build().ValueOrThrow();

        first.Variables.Should().HaveCount(2);
        second.Variables.Should().HaveCount(3);
        second.Find("a").Should().NotBeSameAs(first.Find("a"));
    }

    // ── Programming mistakes ─────────────────────────────────────────────────

    public static TheoryData<string, Action<ModelBuilder, ExpressionHandle>> UsesOfAHandle => new()
    {
        { "Sum", (b, h) => b.Sum([h]) },
        { "Product", (b, h) => b.Product([h]) },
        { "Quotient, numerator", (b, h) => b.Quotient(h, b.Scalar(1)) },
        { "Quotient, denominator", (b, h) => b.Quotient(b.Scalar(1), h) },
        { "Negated", (b, h) => b.Negated(h) },
        { "Reciprocal", (b, h) => b.Reciprocal(h) },
        { "Sqrt", (b, h) => b.Sqrt(h) },
        { "Exponential", (b, h) => b.Exponential(h) },
        { "NaturalLog", (b, h) => b.NaturalLog(h) },
        { "Power", (b, h) => b.Power(h, 2) },
        { "Power, negative", (b, h) => b.Power(h, -2) },
        { "Equality, left", (b, h) => b.Equality(h, b.Scalar(1), AgreementRule.Mutual, SolvingRole.Equation) },
        { "Equality, right", (b, h) => b.Equality(b.Scalar(1), h, AgreementRule.Mutual, SolvingRole.Equation) },
        { "SimpleComparison, left", (b, h) => b.SimpleComparison(h, b.Scalar(1), _ceilingBelowNominal) },
        { "SimpleComparison, right", (b, h) => b.SimpleComparison(b.Scalar(1), h, _ceilingBelowNominal) },
        { "Compare, left", (b, h) => b.Compare(h, BinaryOperatorType.DefinitelyLessThan, b.Scalar(1)) },
        { "Compare, right", (b, h) => b.Compare(b.Scalar(1), BinaryOperatorType.DefinitelyLessThan, h) },
    };

    [Theory]
    [MemberData(nameof(UsesOfAHandle))]
    public void AHandleFromAnotherBuilderIsRefusedAndNothingIsAdded(
        string use, Action<ModelBuilder, ExpressionHandle> call)
    {
        var bldr = NewBuilder();
        var stranger = NewBuilder().Variable("x", Number(1));

        FluentActions.Invoking(() => call(bldr, stranger)).Should().Throw<ArgumentException>(use);

        var system = bldr.Build().ValueOrThrow();
        system.DerivedExpressions.Should().BeEmpty();
        system.Relationships.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(UsesOfAHandle))]
    public void ANullHandleIsRefused(string use, Action<ModelBuilder, ExpressionHandle> call) =>
        FluentActions.Invoking(() => call(NewBuilder(), null!)).Should().Throw<ArgumentException>(use);

    [Fact]
    public void ARefusedHandleIsNamedByTheParameterItWasPassedAs()
    {
        var bldr = NewBuilder();
        var a = bldr.Variable("a", Meters(1));
        var stranger = NewBuilder().Variable("x", Meters(1));

        bldr.Invoking(b => b.Quotient(a, null!)).Should().Throw<ArgumentNullException>().WithParameterName("denominator");
        bldr.Invoking(b => b.Quotient(stranger, a)).Should().Throw<ArgumentException>().WithParameterName("numerator");
        bldr.Invoking(b => b.Sum([a, stranger])).Should().Throw<ArgumentException>().WithParameterName("addends");
        bldr.Invoking(b => b.Compare(a, BinaryOperatorType.DefinitelyLessThan, stranger))
            .Should().Throw<ArgumentException>().WithParameterName("rhs");
    }

    [Fact]
    public void ANullArgumentThrows()
    {
        var bldr = NewBuilder();
        Action[] calls =
        [
            () => ModelBuilder.Create(null!),
            () => ModelBuilder.Create("a model", null!),
            () => bldr.Variable(null!, Meters(1)),
            () => bldr.Variable(null!, Dimensionality.Length),
            () => bldr.Variable("x", (Measurand)null!),
            () => bldr.Constant(null!, Length.Meter.Quantity(1)),
            () => bldr.ReferenceValue(null!, Meters(1)),
            () => bldr.ReferenceValue("x", null!),
            () => bldr.Sum(null!),
            () => bldr.Product(null!),
        ];

        foreach (var call in calls) call.Should().Throw<ArgumentNullException>();
        bldr.Build().ValueOrThrow().GetAllExpressions().Should().BeEmpty();
    }

    /* `default` is an undefined agreement rule and solving role, and would otherwise build a relationship that
       fails only when it is judged. */
    [Fact]
    public void AnUndefinedEnumValueThrows()
    {
        var bldr = NewBuilder();
        var a = bldr.Variable("a", Meters(1));
        Action[] calls =
        [
            () => bldr.Sum([a], correlation: (UncertaintyCorrelation)99),
            () => bldr.Product([a], correlation: (UncertaintyCorrelation)99),
            () => bldr.Equality(a, a, default, SolvingRole.Equation),
            () => bldr.Equality(a, a, AgreementRule.Mutual, default),
            () => bldr.SimpleComparison(a, a, default),
            () => bldr.Compare(a, (BinaryOperatorType)99, a),
        ];

        foreach (var call in calls) call.Should().Throw<ArgumentOutOfRangeException>();

        var system = bldr.Build().ValueOrThrow();
        system.DerivedExpressions.Should().BeEmpty();
        system.Relationships.Should().BeEmpty();
    }

    // ── ValueOrThrow ─────────────────────────────────────────────────────────

    [Fact]
    public void ValueOrThrowListsEveryProblem()
    {
        var bldr = NewBuilder();
        bldr.Product([], name: "empty");
        bldr.Variable("", Meters(1));
        var built = bldr.Build();

        var thrown = built.Invoking(b => b.ValueOrThrow()).Should().Throw<ModelBuildException>().Which;

        thrown.Problems.Should().BeEquivalentTo(Problems(bldr));
        thrown.Problems.Should().HaveCount(2);
        foreach (var problem in thrown.Problems) thrown.Message.Should().Contain(problem.Message);
    }

    [Fact]
    public void ValueOrThrowOnAFailureWithNoProblemsGivesItsMessage()
    {
        Either<ExpressionSystem> failed = new Failure(FailureReason.Invalid, "not a model");

        failed.Invoking(f => f.ValueOrThrow()).Should().Throw<ModelBuildException>()
            .WithMessage("not a model").Which.Problems.Should().BeEmpty();
    }
}
