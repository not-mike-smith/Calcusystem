using System.Globalization;
using System.Runtime.CompilerServices;
using Calcusystem.Authoring.Drafts;
using Calcusystem.Authoring.Enums;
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
/// <b>A modeling mistake does not throw.</b> Dimensions that do not agree, or a name used twice, come back from
/// <see cref="Build"/>, all of them at once.
/// </para>
/// <para>
/// A programming mistake throws: a null argument, a handle from another builder
/// (<see cref="ArgumentException"/>), or an enum value that is not defined. A call that throws adds nothing.
/// </para>
/// </remarks>
public sealed class ModelBuilder
{
    // An operand longer than this is shown as its kind alone. Without a limit, an unnamed node used twice would
    // double the length of the text at every level above it.
    private const int LongestOperandShown = 60;

    private readonly SystemDraft _draft;

    /// <summary>What each node is called in a problem, by id.</summary>
    private readonly Dictionary<string, string> _descriptions = [];

    private ModelBuilder(SystemDraft draft) => _draft = draft;

    /// <summary>Starts an empty model.</summary>
    /// <param name="name">What to call the system.</param>
    /// <param name="description">Optional longer description.</param>
    public static ModelBuilder Create(string name, string description = "")
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);
        return new ModelBuilder(SystemDraft.Create(name, description));
    }

    /// <summary>Adds a variable with a value, whose dimensionality it takes.</summary>
    public ExpressionHandle Variable(string name, Measurand value, IProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return AddQuantity(ExpressionDraftType.Variable, name, value.Dimensionality, value, provenance);
    }

    /// <summary>Adds a variable with no value yet: an unknown, or an input to set on the built system.</summary>
    public ExpressionHandle Variable(string name, Dimensionality dimensionality, IProvenance? provenance = null) =>
        AddQuantity(ExpressionDraftType.Variable, name, dimensionality, value: null, provenance);

    /// <summary>Adds a constant: a named value with no uncertainty, which cannot change once built.</summary>
    public ExpressionHandle Constant(string name, Quantity value, IProvenance? provenance = null) =>
        AddQuantity(
            ExpressionDraftType.Constant, name, value.Dimensionality, value.WithoutUncertainty(), provenance);

    /// <summary>Adds a reference value: a named value with uncertainty, which cannot change once built.</summary>
    /// <remarks>A value with no uncertainty is reported by <see cref="Build"/>. Use <see cref="Constant"/> for one.</remarks>
    public ExpressionHandle ReferenceValue(string name, Measurand value, IProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return AddQuantity(ExpressionDraftType.ReferenceValue, name, value.Dimensionality, value, provenance);
    }

    /// <summary>Adds a scalar: an unnamed, dimensionless, exact coefficient, such as the 2 in <c>2·π·r</c>.</summary>
    public ExpressionHandle Scalar(double value)
    {
        var draft = _draft.AddScalar(value);
        var number = value.ToString(CultureInfo.InvariantCulture);
        _descriptions.Add(draft.Id, $"{nameof(Scalar)} {number}");
        return new ExpressionHandle(this, draft.Id, number);
    }

    /// <summary>Adds the sum of <paramref name="addends"/>, which must share a dimensionality.</summary>
    public ExpressionHandle Sum(
        IEnumerable<ExpressionHandle> addends,
        string? name = null,
        UncertaintyCorrelation correlation = UncertaintyCorrelation.Uncorrelated) =>
        AddComputed(ExpressionDraftType.Sum, Own(addends), name, correlation);

    /// <summary>Adds the product of <paramref name="factors"/>.</summary>
    /// <remarks>
    /// The correlation applies to every factor alike. For a factor used more than once, pass
    /// <see cref="Power"/> as one factor, so that only the repeated factor is correlated with itself.
    /// </remarks>
    public ExpressionHandle Product(
        IEnumerable<ExpressionHandle> factors,
        string? name = null,
        UncertaintyCorrelation correlation = UncertaintyCorrelation.Uncorrelated) =>
        AddComputed(ExpressionDraftType.Product, Own(factors), name, correlation);

    /// <summary>Adds <paramref name="numerator"/> divided by <paramref name="denominator"/>.</summary>
    public ExpressionHandle Quotient(ExpressionHandle numerator, ExpressionHandle denominator, string? name = null) =>
        AddComputed(ExpressionDraftType.Quotient, [Own(numerator), Own(denominator)], name);

    /// <summary>Adds the negation of <paramref name="operand"/>.</summary>
    public ExpressionHandle Negated(ExpressionHandle operand, string? name = null) =>
        AddComputed(ExpressionDraftType.Negated, [Own(operand)], name);

    /// <summary>Adds one divided by <paramref name="operand"/>.</summary>
    public ExpressionHandle Reciprocal(ExpressionHandle operand, string? name = null) =>
        AddComputed(ExpressionDraftType.Reciprocal, [Own(operand)], name);

    /// <summary>Adds the square root of <paramref name="operand"/>, whose dimensional exponents must be even.</summary>
    public ExpressionHandle Sqrt(ExpressionHandle operand, string? name = null) =>
        AddComputed(ExpressionDraftType.Sqrt, [Own(operand)], name);

    /// <summary>Adds <c>e</c> raised to <paramref name="operand"/>, which must be dimensionless.</summary>
    public ExpressionHandle Exponential(ExpressionHandle operand, string? name = null) =>
        AddComputed(ExpressionDraftType.Exponential, [Own(operand)], name);

    /// <summary>Adds the natural log of <paramref name="operand"/>, which must be dimensionless.</summary>
    public ExpressionHandle NaturalLog(ExpressionHandle operand, string? name = null) =>
        AddComputed(ExpressionDraftType.NaturalLog, [Own(operand)], name);

    /// <summary>Adds <paramref name="operand"/> raised to a whole power.</summary>
    /// <param name="operand">What to raise.</param>
    /// <param name="exponent">2 or more, or −1 or less.</param>
    /// <param name="name">What to call the result.</param>
    /// <remarks>
    /// The copies of <paramref name="operand"/> are correlated with each other, because they are one quantity: a
    /// square has twice the relative uncertainty. A negative exponent is the reciprocal of the positive one.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="exponent"/> is 0 or 1.</exception>
    public ExpressionHandle Power(ExpressionHandle operand, int exponent, string? name = null)
    {
        Own(operand);

        if (exponent is 0 or 1 or int.MinValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exponent), exponent, "A power takes an exponent of 2 or more, or of -1 or less.");
        }

        var written = (nameof(Power), $"{operand}, {exponent.ToString(CultureInfo.InvariantCulture)}");

        if (exponent < 0)
        {
            var inverted = exponent == -1 ? operand : Power(operand, -exponent);
            return AddComputed(ExpressionDraftType.Reciprocal, [inverted], name, written: written);
        }

        return AddComputed(
            ExpressionDraftType.Product,
            [.. Enumerable.Repeat(operand, exponent)],
            name,
            UncertaintyCorrelation.Correlated,
            written);
    }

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
        IProvenance? provenance = null)
    {
        ThrowIfUndefined(agreement);
        ThrowIfUndefined(solvingRole);

        var draft = AddRelationship(BinaryOperatorType.Equality, lhs, rhs, name, description, provenance);
        draft.Agreement = agreement;
        draft.SolvingRole = solvingRole;
    }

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
        IProvenance? provenance = null)
    {
        ThrowIfUndefined(rule.Lhs);
        ThrowIfUndefined(rule.MustBe);
        ThrowIfUndefined(rule.Rhs);

        AddRelationship(BinaryOperatorType.SimpleComparison, lhs, rhs, name, description, provenance).Rule = rule;
    }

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
        IProvenance? provenance = null)
    {
        ThrowIfUndefined(type);

        if (type is BinaryOperatorType.Equality or BinaryOperatorType.SimpleComparison)
        {
            throw new ArgumentException($"{type} needs more than a kind. Use the method of that name.", nameof(type));
        }

        AddRelationship(type, lhs, rhs, name, description, provenance);
    }

    /// <summary>Builds the model, or reports everything that stops it.</summary>
    /// <returns>
    /// The system, or a <c>Failure&lt;IReadOnlyList&lt;DraftProblem&gt;&gt;</c> with every problem. Each message starts
    /// with the node it is about, such as <c>Sum(L, m) 'total'</c>.
    /// </returns>
    /// <remarks>
    /// The builder can be used again afterward, and each build makes a new system. Call
    /// <see cref="BuildResultExtensions.ValueOrThrow"/> on the result for an exception instead.
    /// </remarks>
    public Either<ExpressionSystem> Build()
    {
        var built = _draft.Build();

        return built.TryGetFailure(out var failure) && failure is Failure<IReadOnlyList<DraftProblem>> detailed
            ? detailed with { Detail = [.. detailed.Detail.Select(Described)] }
            : built;
    }

    /// <summary>The problem with its node described, and the node's id replaced where the message quotes it.</summary>
    private DraftProblem Described(DraftProblem problem) =>
        problem.NodeId is { } id && _descriptions.TryGetValue(id, out var description)
            ? problem with { Message = $"{description}: {problem.Message.Replace($"'{id}'", description)}" }
            : problem;

    private ExpressionHandle AddQuantity(
        ExpressionDraftType type,
        string name,
        Dimensionality dimensionality,
        Measurand? value,
        IProvenance? provenance)
    {
        ArgumentNullException.ThrowIfNull(name);

        var draft = _draft.AddExpression(type);
        draft.Name = name;
        draft.Dimensionality = dimensionality;
        draft.Value = value;
        draft.Provenance = provenance;
        return Handle(draft, type.ToString(), type.ToString());
    }

    /// <param name="type">The kind of node.</param>
    /// <param name="operands">Its operands, in order, already checked to be this builder's.</param>
    /// <param name="name">Its name, or null for none.</param>
    /// <param name="correlation">How its operands are correlated.</param>
    /// <param name="written">The call the caller wrote, where it was not the kind and the operands.</param>
    private ExpressionHandle AddComputed(
        ExpressionDraftType type,
        IReadOnlyList<ExpressionHandle> operands,
        string? name,
        UncertaintyCorrelation correlation = UncertaintyCorrelation.Uncorrelated,
        (string Method, string Arguments)? written = null)
    {
        ThrowIfUndefined(correlation);

        var draft = _draft.AddExpression(type);
        draft.Name = name;
        draft.OperandIds.AddRange(operands.Select(operand => operand.Id));
        draft.UncertaintyCorrelation = correlation;

        var (method, arguments) = written ?? (type.ToString(), string.Join(", ", operands));
        return Handle(draft, method, $"{method}({arguments})");
    }

    private RelationshipDraft AddRelationship(
        BinaryOperatorType type,
        ExpressionHandle lhs,
        ExpressionHandle rhs,
        string? name,
        string? description,
        IProvenance? provenance)
    {
        Own(lhs);
        Own(rhs);

        var draft = _draft.AddRelationship(type);
        draft.LhsId = lhs.Id;
        draft.RhsId = rhs.Id;
        draft.Name = name;
        draft.Description = description;
        draft.Provenance = provenance;
        _descriptions.Add(draft.Id, Named($"{type}({lhs}, {rhs})", name));
        return draft;
    }

    /// <summary>The handle, once it is known to be this builder's.</summary>
    private ExpressionHandle Own(
        ExpressionHandle handle,
        [CallerArgumentExpression(nameof(handle))] string? parameter = null)
    {
        ArgumentNullException.ThrowIfNull(handle, parameter);

        return ReferenceEquals(handle.Builder, this)
            ? handle
            : throw new ArgumentException($"'{handle}' belongs to another builder.", parameter);
    }

    private List<ExpressionHandle> Own(
        IEnumerable<ExpressionHandle> handles,
        [CallerArgumentExpression(nameof(handles))] string? parameter = null)
    {
        ArgumentNullException.ThrowIfNull(handles, parameter);
        return [.. handles.Select(handle => Own(handle, parameter))];
    }

    private static void ThrowIfUndefined<TEnum>(
        TEnum value,
        [CallerArgumentExpression(nameof(value))] string? parameter = null)
        where TEnum : struct, Enum
    {
        if (! Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameter, value, $"Not a defined {typeof(TEnum).Name}.");
        }
    }

    private ExpressionHandle Handle(ExpressionDraft draft, string method, string text)
    {
        _descriptions.Add(draft.Id, Named(text, draft.Name));

        var label = draft.Name is { Length: > 0 } name ? name
            : text.Length <= LongestOperandShown ? text
            : $"{method}(…)";

        return new ExpressionHandle(this, draft.Id, label);
    }

    private static string Named(string text, string? name) => string.IsNullOrEmpty(name) ? text : $"{text} '{name}'";
}
