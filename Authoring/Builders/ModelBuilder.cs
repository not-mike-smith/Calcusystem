using Calcusystem.Authoring.Drafts;
using Calcusystem.Core.Either;
using Calcusystem.DimensionedExpression.BinaryOperators;
using Calcusystem.DimensionedExpression.Enums;
using Calcusystem.DimensionedExpression.Interfaces;
using Calcusystem.DimensionedExpression.Systems;
using Calcusystem.Measurement.Enums;
using Calcusystem.Measurement.Primitives;

namespace Calcusystem.Authoring.Builders;

/// <summary>Builds a model in C#: add its expressions and relationships, then <see cref="Build"/> it.</summary>
/// <remarks>
/// <para>
/// <b>A modelling mistake does not throw.</b> Dimensions that do not agree, or a name used twice, come back from
/// <see cref="Build"/>, all of them at once.
/// </para>
/// <para>
/// A programming mistake throws: a null argument, a handle from another builder
/// (<see cref="ArgumentException"/>), or an enum value that is not defined. A call that throws adds nothing.
/// </para>
/// </remarks>
public sealed class ModelBuilder
{
    private ModelBuilder(SystemDraft draft) => throw new NotImplementedException();

    /// <summary>Starts an empty model.</summary>
    /// <param name="name">What to call the system.</param>
    /// <param name="description">Optional longer description.</param>
    public static ModelBuilder Create(string name, string description = "") => throw new NotImplementedException();

    /// <summary>Adds a variable with a value, whose dimensionality it takes.</summary>
    public ExpressionHandle Variable(string name, Measurand value, IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Adds a variable with no value yet: an unknown, or an input to set on the built system.</summary>
    public ExpressionHandle Variable(string name, Dimensionality dimensionality, IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Adds a constant: a named value with no uncertainty, which cannot change once built.</summary>
    public ExpressionHandle Constant(string name, Quantity value, IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Adds a reference value: a named value with uncertainty, which cannot change once built.</summary>
    /// <remarks>A value with no uncertainty is reported by <see cref="Build"/>. Use <see cref="Constant"/> for one.</remarks>
    public ExpressionHandle ReferenceValue(string name, Measurand value, IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Adds a scalar: an unnamed, dimensionless, exact coefficient, such as the 2 in <c>2·π·r</c>.</summary>
    public ExpressionHandle Scalar(double value) => throw new NotImplementedException();

    /// <summary>Adds the sum of <paramref name="addends"/>, which must share a dimensionality.</summary>
    public ExpressionHandle Sum(
        IEnumerable<ExpressionHandle> addends,
        string? name = null,
        UncertaintyCorrelation correlation = UncertaintyCorrelation.Uncorrelated) =>
        throw new NotImplementedException();

    /// <summary>Adds the product of <paramref name="factors"/>.</summary>
    /// <remarks>
    /// The correlation applies to every factor alike. For a factor used more than once, pass
    /// <see cref="Power"/> as one factor, so that only the repeated factor is correlated with itself.
    /// </remarks>
    public ExpressionHandle Product(
        IEnumerable<ExpressionHandle> factors,
        string? name = null,
        UncertaintyCorrelation correlation = UncertaintyCorrelation.Uncorrelated) =>
        throw new NotImplementedException();

    /// <summary>Adds <paramref name="numerator"/> divided by <paramref name="denominator"/>.</summary>
    public ExpressionHandle Quotient(ExpressionHandle numerator, ExpressionHandle denominator, string? name = null) =>
        throw new NotImplementedException();

    /// <summary>Adds the negation of <paramref name="operand"/>.</summary>
    public ExpressionHandle Negated(ExpressionHandle operand, string? name = null) => throw new NotImplementedException();

    /// <summary>Adds one divided by <paramref name="operand"/>.</summary>
    public ExpressionHandle Reciprocal(ExpressionHandle operand, string? name = null) => throw new NotImplementedException();

    /// <summary>Adds the square root of <paramref name="operand"/>, whose dimensional exponents must be even.</summary>
    public ExpressionHandle Sqrt(ExpressionHandle operand, string? name = null) => throw new NotImplementedException();

    /// <summary>Adds <c>e</c> raised to <paramref name="operand"/>, which must be dimensionless.</summary>
    public ExpressionHandle Exponential(ExpressionHandle operand, string? name = null) => throw new NotImplementedException();

    /// <summary>Adds the natural log of <paramref name="operand"/>, which must be dimensionless.</summary>
    public ExpressionHandle NaturalLog(ExpressionHandle operand, string? name = null) => throw new NotImplementedException();

    /// <summary>Adds <paramref name="operand"/> raised to a whole power.</summary>
    /// <param name="operand">What to raise.</param>
    /// <param name="exponent">2 or more, or −1 or less.</param>
    /// <param name="name">What to call the result.</param>
    /// <remarks>
    /// Built as a product of copies of <paramref name="operand"/>, correlated with each other because they are one
    /// quantity, so a square has twice the relative
    /// uncertainty. A negative exponent is the reciprocal of the positive one.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="exponent"/> is 0 or 1.</exception>
    public ExpressionHandle Power(ExpressionHandle operand, int exponent, string? name = null) =>
        throw new NotImplementedException();

    /// <summary>Asserts that two expressions are equal.</summary>
    /// <param name="lhs">The left side.</param>
    /// <param name="rhs">The right side.</param>
    /// <param name="agreement">How strictly to read "equal".</param>
    /// <param name="solvingRole">Whether this determines a value, or checks one.</param>
    /// <param name="name">What to call it. Expressions and relationships share one set of names.</param>
    /// <param name="description">Optional longer description.</param>
    /// <param name="provenance">Optional record of where the relationship came from.</param>
    public void Equality(
        ExpressionHandle lhs,
        ExpressionHandle rhs,
        AgreementRule agreement,
        SolvingRole solvingRole,
        string? name = null,
        string? description = null,
        IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Requires that one comparison between the two sides holds, for a rule no named kind covers.</summary>
    /// <param name="lhs">The value under test.</param>
    /// <param name="rhs">What it is tested against.</param>
    /// <param name="rule">The comparison to make.</param>
    /// <param name="name">What to call it. Expressions and relationships share one set of names.</param>
    /// <param name="description">Optional longer description.</param>
    /// <param name="provenance">Optional record of where the relationship came from.</param>
    public void SimpleComparison(
        ExpressionHandle lhs,
        ExpressionHandle rhs,
        ComparisonRule rule,
        string? name = null,
        string? description = null,
        IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Requires that <paramref name="lhs"/> stands in the given relation to <paramref name="rhs"/>.</summary>
    /// <param name="lhs">The value under test.</param>
    /// <param name="type">The relation, such as <see cref="BinaryOperatorType.DefinitelyLessThan"/>.</param>
    /// <param name="rhs">What it is tested against.</param>
    /// <param name="name">What to call it. Expressions and relationships share one set of names.</param>
    /// <param name="description">Optional longer description.</param>
    /// <param name="provenance">Optional record of where the relationship came from.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="type"/> is <see cref="BinaryOperatorType.Equality"/> or
    /// <see cref="BinaryOperatorType.SimpleComparison"/>, which need more than a kind. Use
    /// <see cref="Equality"/> or <see cref="SimpleComparison"/>.
    /// </exception>
    public void Compare(
        ExpressionHandle lhs,
        BinaryOperatorType type,
        ExpressionHandle rhs,
        string? name = null,
        string? description = null,
        IProvenance? provenance = null) =>
        throw new NotImplementedException();

    /// <summary>Builds the model, or reports everything that stops it.</summary>
    /// <returns>
    /// The system, or a <c>Failure&lt;IReadOnlyList&lt;DraftProblem&gt;&gt;</c> with every problem. Each message starts
    /// with the node it is about, such as <c>Sum(L, m) 'total'</c>.
    /// </returns>
    /// <remarks>
    /// The builder can be used again afterward, and each build makes a new system. Call
    /// <see cref="BuildResultExtensions.ValueOrThrow"/> on the result for an exception instead.
    /// </remarks>
    public Either<ExpressionSystem> Build() => throw new NotImplementedException();
}
