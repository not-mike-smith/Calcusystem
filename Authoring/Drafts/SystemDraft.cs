using Calcusystem.Authoring.Enums;
using Calcusystem.Core.Either;
using Calcusystem.Core.Enums;
using Calcusystem.Core.Identity;
using Calcusystem.Core.Interfaces;
using Calcusystem.DimensionedExpression.BinaryOperators;
using Calcusystem.DimensionedExpression.Enums;
using Calcusystem.DimensionedExpression.Exceptions;
using Calcusystem.DimensionedExpression.Expressions;
using Calcusystem.DimensionedExpression.Interfaces;
using Calcusystem.DimensionedExpression.Names;
using Calcusystem.DimensionedExpression.Snapshots;
using Calcusystem.DimensionedExpression.Systems;
using Calcusystem.Measurement.Primitives;

namespace Calcusystem.Authoring.Drafts;

/// <summary>
/// A system under construction: mutable, freely invalid, and able to report what stands between it and an
/// <see cref="ExpressionSystem"/>.
/// </summary>
/// <remarks>
/// <para>
/// An <see cref="ExpressionSystem"/> refuses to exist in a half-built state — operands are fixed at
/// construction, a sum checks its addends agree, and <c>Add</c> rejects a cross-dimensional relationship. Those
/// rules are what make the built graph safe to cache and walk, and they are also exactly what an editor cannot
/// honor between one keystroke and the next. A draft holds the half-built state instead; building is where the
/// rules apply.
/// </para>
/// <para>
/// <b>Nothing here throws for a modelling mistake.</b> Problems come back as data from
/// <see cref="Validate"/> and <see cref="Build"/>, each naming the node at fault.
/// </para>
/// <para>
/// Ids are fixed when a node is created and carry through to the built system, so a front-end can hold
/// references across a build.
/// </para>
/// </remarks>
public sealed class SystemDraft
{
    // Lists rather than maps keyed by id, so a reused id keeps both nodes and is reported instead of one node
    // silently replacing the other.
    private readonly List<ExpressionDraft> _expressions = [];
    private readonly List<RelationshipDraft> _relationships = [];

    private SystemDraft(string id, string name, string description)
    {
        Id = id;
        Name = name;
        Description = description;
    }

    /// <summary>Starts an empty draft.</summary>
    /// <param name="name">What to call the system.</param>
    /// <param name="description">Optional longer description.</param>
    /// <param name="id">The id to build the system under, or null for a fresh one.</param>
    public static SystemDraft Create(string name, string description = "", string? id = null) =>
        new(id ?? NewId(), name, description);

    /// <summary>Identifies the system this draft builds.</summary>
    public string Id { get; }

    /// <summary>What to call the system.</summary>
    public string Name { get; set; }

    /// <summary>Optional longer description.</summary>
    public string Description { get; set; }

    /// <summary>Every expression node in the draft, in no particular order.</summary>
    public IReadOnlyCollection<ExpressionDraft> Expressions => _expressions.AsReadOnly();

    /// <summary>Every relationship in the draft, in no particular order.</summary>
    public IReadOnlyCollection<RelationshipDraft> Relationships => _relationships.AsReadOnly();

    /// <summary>Adds an expression node of any kind, typed or not.</summary>
    /// <param name="type">Which kind to build, or null to leave the choice for later.</param>
    /// <param name="id">The id to use, or null for a fresh one.</param>
    public ExpressionDraft AddExpression(ExpressionDraftType? type = null, string? id = null)
    {
        var draft = new ExpressionDraft(id ?? NewId()) { Type = type };
        _expressions.Add(draft);
        return draft;
    }

    /// <summary>Adds a variable, the one kind with anything to supply up front.</summary>
    /// <param name="name">What to call it.</param>
    /// <param name="dimensionality">Its dimensionality, which it cannot be built without.</param>
    /// <param name="id">The id to use, or null for a fresh one.</param>
    public ExpressionDraft AddVariable(
        string? name = null,
        Dimensionality? dimensionality = null,
        string? id = null)
    {
        var draft = AddExpression(ExpressionDraftType.Variable, id);
        draft.Name = name;
        draft.Dimensionality = dimensionality;
        return draft;
    }

    /// <summary>Adds a constant: a named value with no uncertainty.</summary>
    /// <param name="name">What to call it.</param>
    /// <param name="value">Its value, whose dimensionality the node declares.</param>
    /// <param name="id">The id to use, or null for a fresh one.</param>
    public ExpressionDraft AddConstant(string? name = null, Measurand? value = null, string? id = null) =>
        AddGiven(ExpressionDraftType.Constant, name, value, id);

    /// <summary>Adds a reference value: a named value with uncertainty.</summary>
    /// <param name="name">What to call it.</param>
    /// <param name="value">Its value, whose dimensionality the node declares.</param>
    /// <param name="id">The id to use, or null for a fresh one.</param>
    public ExpressionDraft AddReferenceValue(string? name = null, Measurand? value = null, string? id = null) =>
        AddGiven(ExpressionDraftType.ReferenceValue, name, value, id);

    private ExpressionDraft AddGiven(ExpressionDraftType type, string? name, Measurand? value, string? id)
    {
        var draft = AddExpression(type, id);
        draft.Name = name;
        draft.Value = value;
        draft.Dimensionality = value?.Dimensionality;
        return draft;
    }

    /// <summary>Adds a scalar: an unnamed, dimensionless coefficient with no uncertainty.</summary>
    /// <param name="value">The number, or null to leave it for later.</param>
    /// <param name="id">The id to use, or null for a fresh one.</param>
    public ExpressionDraft AddScalar(double? value = null, string? id = null)
    {
        var draft = AddExpression(ExpressionDraftType.Scalar, id);
        draft.Value = value is { } number
            ? new Quantity(number, Dimensionality.Dimensionless).WithoutUncertainty()
            : null;
        return draft;
    }

    /// <summary>Adds a relationship, typed or not.</summary>
    /// <param name="type">Which operator to build, or null to leave the choice for later.</param>
    /// <param name="id">The id to use, or null for a fresh one.</param>
    public RelationshipDraft AddRelationship(BinaryOperatorType? type = null, string? id = null)
    {
        var draft = new RelationshipDraft(id ?? NewId()) { Type = type };
        _relationships.Add(draft);
        return draft;
    }

    /// <summary>The expression node with this id, or null if the draft holds none.</summary>
    /// <remarks>Where the id is reused, the first node added with it.</remarks>
    public ExpressionDraft? Expression(string id) => _expressions.FirstOrDefault(e => e.Id == id);

    /// <summary>The relationship with this id, or null if the draft holds none.</summary>
    /// <remarks>Where the id is reused, the first relationship added with it.</remarks>
    public RelationshipDraft? Relationship(string id) => _relationships.FirstOrDefault(r => r.Id == id);

    /// <summary>The expression node with this name, or null if the draft holds none.</summary>
    /// <remarks>
    /// Compared after normalization, and case-sensitively. Where the name is reused, the first node added with
    /// it. A relationship's name finds nothing here; see <see cref="RelationshipByName"/>. Neither does a
    /// scalar's, which is ignored.
    /// </remarks>
    public ExpressionDraft? ByName(string name) =>
        Stated(name) is { } wanted
            ? _expressions.FirstOrDefault(e => string.Equals(NameRead(e), wanted, StringComparison.Ordinal))
            : null;

    /// <summary>The name a node's kind reads: the draft's, or none for a scalar.</summary>
    private static string? NameRead(ExpressionDraft draft) =>
        draft.Type is { } type && type.ReadsOnlyItsValue() ? null : draft.Name;

    /// <summary>The relationship with this name, or null if the draft holds none.</summary>
    /// <remarks>Compared as <see cref="ByName"/> compares.</remarks>
    public RelationshipDraft? RelationshipByName(string name) =>
        Stated(name) is { } wanted
            ? _relationships.FirstOrDefault(r => string.Equals(r.Name, wanted, StringComparison.Ordinal))
            : null;

    /// <summary>The name in the form drafts hold it, or null where it states no name at all.</summary>
    private static string? Stated(string? name) => string.IsNullOrEmpty(name) ? null : NodeName.Normalized(name);

    /// <summary>Removes the expression or relationship with this id.</summary>
    /// <returns>Whether anything was removed.</returns>
    /// <remarks>
    /// References to it are left where they are, and come back from <see cref="Validate"/> as
    /// <see cref="DraftProblemKind.ReferenceNotFound"/>. Scrubbing them would silently discard structure the
    /// author built, and a dangling reference is the more useful thing to show them.
    /// </remarks>
    public bool Remove(string id) =>
        _expressions.RemoveAll(e => e.Id == id) + _relationships.RemoveAll(r => r.Id == id) > 0;

    /// <summary>Everything standing between this draft and a built system. Empty means it builds.</summary>
    /// <remarks>
    /// Reads the problems off a <see cref="Build"/>, so this and that cannot disagree about whether the draft is
    /// valid.
    /// </remarks>
    public IReadOnlyList<DraftProblem> Validate() =>
        Build().Match(_ => [], failure => Problems(failure));

    /// <summary>The problems a build failure carries, or none if it failed some other way.</summary>
    private static IReadOnlyList<DraftProblem> Problems(Failure failure) =>
        failure is Failure<IReadOnlyList<DraftProblem>> detailed ? detailed.Detail : [];

    /// <summary>Builds the draft into an <see cref="ExpressionSystem"/>, or reports why it cannot be.</summary>
    /// <returns>
    /// The built system, or a failure whose detail is the <see cref="DraftProblem"/>s that stopped it — a
    /// <c>Failure&lt;IReadOnlyList&lt;DraftProblem&gt;&gt;</c>, which <see cref="Validate"/> reads back and a
    /// report renders.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Two passes, because the domain cannot be asked about a node until the node can be constructed at all.
    /// The first checks shape — a kind chosen, a usable name, operand slots filled, references resolvable, no
    /// cycles. The
    /// second constructs each node in dependency order and <b>relays whatever the domain refuses</b>, rather
    /// than restating the domain's rules here where the two could drift apart.
    /// </para>
    /// <para>
    /// A node whose operand failed is not reported as well — one cause gives one problem, not a cascade up every
    /// node above it.
    /// </para>
    /// <para>
    /// The second pass relies on every expression type settling its dimensional rules at construction. A type
    /// that deferred one to a later read would pass here and refuse later, with no node named.
    /// </para>
    /// </remarks>
    public Either<ExpressionSystem> Build()
    {
        var found = new List<DraftProblem>();
        var unbuildable = new HashSet<string>();

        var expressionIds = ExpressionIds();

        ReportDuplicateIds(found, unbuildable);
        ReportDuplicateNames(found);
        var candidates = ShapedWellEnoughToTry(expressionIds, found, unbuildable);
        var built = BuildExpressions(candidates, found, unbuildable);
        var operators = BuildRelationships(expressionIds, built, found, unbuildable);

        // Started empty and then added to, so a relationship the system refuses is reported on that relationship.
        // Where the draft has problems already the system is only asked about relationships and never returned, so
        // it does not take the draft's id, which may itself be unusable.
        var system = found.Count == 0
            ? ExpressionSystem.FromSnapshot(
                new ExpressionSystemSnapshot(Id, Name, Description, [], [], [], [], []), built)
            : ExpressionSystem.Create(Name, Description);

        // Not guarded: an expression can be refused here only for a name another node has, and every such name
        // was reported above, so this line is not reached with one. A throw would be a defect in this class.
        if (found.Count == 0)
        {
            foreach (var expression in built.Expressions) system.Add(expression);
        }

        // Added even where the draft has other problems, so a relationship the system refuses is reported with them.
        foreach (var op in operators) TryAdd(system, op, found);

        return found.Count > 0 ? Stopped(found) : system;
    }

    /// <summary>
    /// The problems, as a failure carrying all of them rather than one message naming the first.
    /// </summary>
    /// <remarks>
    /// <c>Unprocessable</c> rather than <c>Invalid</c>: the request to build is perfectly well formed, and it is
    /// the draft that is not ready.
    /// </remarks>
    private static Failure<IReadOnlyList<DraftProblem>> Stopped(IReadOnlyList<DraftProblem> problems) =>
        new(FailureReason.Unprocessable,
            problems.Count == 1
                ? "One problem stops this draft from building."
                : $"{problems.Count} problems stop this draft from building.",
            problems);

    // `Add` is the last place a dimensional mismatch can surface, because it compares the two sides of a
    // relationship rather than anything within one expression.
    private static void TryAdd(ExpressionSystem system, IBinaryOperator op, List<DraftProblem> found)
    {
        try
        {
            system.Add(op);
        }
        catch (DuplicateNameException) when (found.Any(p => p.Kind is DraftProblemKind.DuplicateName))
        {
            // Already reported, on each node that has the name.
        }
        catch (Exception e)
        {
            found.Add(new DraftProblem(DraftProblemKind.DomainRule, op.Id, e.Message));
        }
    }

    /// <summary>Reports each node whose name another node also has.</summary>
    /// <remarks>
    /// Expressions and relationships share one namespace. Only valid names are compared; an invalid one is
    /// reported as that instead. A node with a reused name is still built, because operands refer to ids and
    /// stay unambiguous, so the nodes above it are still checked.
    /// </remarks>
    private void ReportDuplicateNames(List<DraftProblem> found)
    {
        var named = _expressions.Select(e => (e.Id, Name: NameRead(e)))
            .Concat(_relationships.Select(r => (r.Id, r.Name)))
            .Where(node => NodeName.Problem(node.Name) is null)
            .GroupBy(node => node.Name!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1);

        foreach (var sharing in named)
        {
            var message = $"{sharing.Count()} nodes are named '{sharing.Key}'.";
            foreach (var (id, _) in sharing) found.Add(new DraftProblem(DraftProblemKind.DuplicateName, id, message));
        }
    }

    /// <summary>What is wrong with a node's name on its own, or null if nothing is.</summary>
    /// <remarks>The rule is the domain's, asked through <see cref="NodeName"/> and not restated here.</remarks>
    /// <param name="name">The name to check.</param>
    /// <param name="requiredOf">What to call the kind of node that must have a name, or null where it need not.</param>
    /// <param name="nodeId">The node the name is on.</param>
    private static DraftProblem? NameProblem(string? name, string? requiredOf, string nodeId)
    {
        if (string.IsNullOrEmpty(name))
        {
            return requiredOf is not null
                ? new DraftProblem(DraftProblemKind.NameMissing, nodeId, $"A {requiredOf} needs a name.")
                : null;
        }

        return NodeName.Problem(name) is { } why
            ? new DraftProblem(DraftProblemKind.NameInvalid, nodeId, why)
            : null;
    }

    /// <summary>Reports each id more than one node claims, once.</summary>
    /// <remarks>
    /// An id two expressions share is also marked unbuildable: an operand naming it could mean either, so neither
    /// is built and whatever refers to it stays silent. An id an expression shares only with a relationship is
    /// unambiguous as an operand, so that expression is still built.
    /// </remarks>
    private void ReportDuplicateIds(List<DraftProblem> found, HashSet<string> unbuildable)
    {
        var claims = _expressions.Select(e => e.Id).Concat(_relationships.Select(r => r.Id))
            .GroupBy(id => id, StringComparer.Ordinal)
            .Where(g => g.Count() > 1);

        foreach (var claim in claims)
        {
            found.Add(new DraftProblem(
                DraftProblemKind.DuplicateId,
                claim.Key,
                $"{claim.Count()} nodes claim this id."));
        }

        foreach (var id in _expressions.GroupBy(e => e.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            unbuildable.Add(id.Key);
        }
    }

    // Built once per build: the editor rebuilds on every edit, so a scan per operand would add up.
    private HashSet<string> ExpressionIds() => _expressions.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The expression drafts whose shape allows the domain to be asked about them at all. Anything rejected here
    /// is recorded as unbuildable, so nodes above it stay silent.
    /// </summary>
    private List<ExpressionDraft> ShapedWellEnoughToTry(
        HashSet<string> expressionIds,
        List<DraftProblem> found,
        HashSet<string> unbuildable)
    {
        var candidates = new List<ExpressionDraft>();

        foreach (var draft in _expressions)
        {
            if (draft.Type is not { } type)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.TypeNotChosen, draft.Id, "No kind of expression has been chosen."));
                unbuildable.Add(draft.Id);
                continue;
            }

            if (NameProblem(NameRead(draft), type.IsQuantity() ? Noun(type) : null, draft.Id) is { } badName)
            {
                found.Add(badName);
                unbuildable.Add(draft.Id);
                continue;
            }

            if (type.IsLeaf())
            {
                if (LeafProblem(draft, type) is { } badLeaf)
                {
                    found.Add(badLeaf);
                    unbuildable.Add(draft.Id);
                    continue;
                }

                if (! unbuildable.Contains(draft.Id)) candidates.Add(draft);
                continue;
            }

            var operands = draft.OperandIds;

            if (operands.Any(string.IsNullOrWhiteSpace))
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.OperandMissing, draft.Id, "An operand slot is empty."));
                unbuildable.Add(draft.Id);
                continue;
            }

            if (! CountSuitsType(type, operands.Count, out var expected))
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.OperandCountWrong,
                    draft.Id,
                    $"A {type} takes {expected}, not {operands.Count}."));
                unbuildable.Add(draft.Id);
                continue;
            }

            var dangling = operands.Where(id => ! expressionIds.Contains(id!)).ToList();
            if (dangling.Count > 0)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.ReferenceNotFound,
                    draft.Id,
                    $"No node in the draft has id {string.Join(", ", dangling)}."));
                unbuildable.Add(draft.Id);
                continue;
            }

            // Shape is checked even for a reused id, so its own problems are still reported; it is just never built.
            if (! unbuildable.Contains(draft.Id)) candidates.Add(draft);
        }

        return candidates;
    }

    /// <summary>The domain's kind of fixed value for a draft kind, or null where the kind is not one.</summary>
    private static FixedExpressionType? FixedKind(ExpressionDraftType type) => type switch
    {
        ExpressionDraftType.Constant => FixedExpressionType.Constant,
        ExpressionDraftType.ReferenceValue => FixedExpressionType.ReferenceValue,
        ExpressionDraftType.Scalar => FixedExpressionType.Scalar,
        _ => null,
    };

    /// <summary>What a message calls a node of this kind.</summary>
    private static string Noun(ExpressionDraftType type) => type switch
    {
        ExpressionDraftType.Variable => "variable",
        ExpressionDraftType.Constant => "constant",
        ExpressionDraftType.ReferenceValue => "reference value",
        ExpressionDraftType.Scalar => "scalar",
        _ => "node",
    };

    /// <summary>What is wrong with a leaf beyond its name, or null if nothing is. The first problem only.</summary>
    /// <remarks>
    /// Which value a fixed kind accepts is the domain's rule, asked through <see cref="FixedValueRule"/> and not
    /// restated here.
    /// </remarks>
    private static DraftProblem? LeafProblem(ExpressionDraft draft, ExpressionDraftType type)
    {
        if (type.IsQuantity() && draft.Dimensionality is null)
        {
            return new DraftProblem(
                DraftProblemKind.DimensionalityMissing, draft.Id, $"A {Noun(type)} needs a dimensionality.");
        }

        if (FixedKind(type) is not { } kind) return null;

        if (draft.Value is not { } value)
        {
            return new DraftProblem(
                DraftProblemKind.ValueMissing, draft.Id, "A fixed value needs a value. It cannot be left unset.");
        }

        if (type.IsQuantity() && draft.Dimensionality is { } declared && value.Dimensionality != declared)
        {
            return new DraftProblem(
                DraftProblemKind.FixedValueInvalid,
                draft.Id,
                $"The value's dimensionality is {value.Dimensionality}, and the one declared is {declared}.");
        }

        return FixedValueRule.Problem(kind, value) is { } why
            ? new DraftProblem(DraftProblemKind.FixedValueInvalid, draft.Id, why)
            : null;
    }

    private static bool CountSuitsType(ExpressionDraftType type, int count, out string expected)
    {
        switch (type)
        {
            case ExpressionDraftType.Negated:
            case ExpressionDraftType.Reciprocal:
            case ExpressionDraftType.Sqrt:
            case ExpressionDraftType.Exponential:
            case ExpressionDraftType.NaturalLog:
                expected = "exactly one operand";
                return count == 1;
            case ExpressionDraftType.Quotient:
                expected = "exactly two operands";
                return count == 2;
            case ExpressionDraftType.Sum:
            case ExpressionDraftType.Product:
                expected = "at least one operand";
                return count >= 1;
            default:
                expected = "no operands";
                return count == 0;
        }
    }

    /// <summary>
    /// Constructs every candidate whose operands are already constructed, repeatedly, until a pass achieves
    /// nothing.
    /// </summary>
    /// <remarks>
    /// Repeated passes rather than a topological sort, because what is left over when progress stops is exactly
    /// what could not be ordered — a cycle, or a node above something that failed — and the two are told apart
    /// afterwards. One mechanism serves both, and neither needs the order itself.
    /// </remarks>
    private static Resolved BuildExpressions(
        List<ExpressionDraft> candidates,
        List<DraftProblem> found,
        HashSet<string> unbuildable)
    {
        var resolved = new Resolved();
        var remaining = new List<ExpressionDraft>(candidates);

        while (true)
        {
            var progressed = false;

            for (var i = remaining.Count - 1; i >= 0; i--)
            {
                var draft = remaining[i];
                // A leaf reads no operands, so ones left over from another kind do not hold it back.
                if (! draft.Type!.Value.IsLeaf() && ! draft.OperandIds.All(id => resolved.Holds(id!))) continue;

                remaining.RemoveAt(i);
                progressed = true;

                try
                {
                    resolved.Add(Construct(draft, resolved));
                }
                catch (Exception e)
                {
                    found.Add(new DraftProblem(DraftProblemKind.DomainRule, draft.Id, e.Message));
                    unbuildable.Add(draft.Id);
                }
            }

            if (! progressed) break;
        }

        ReportWhatCouldNotBeOrdered(remaining, found, unbuildable);
        return resolved;
    }

    // Everything left when progress stopped is waiting on an operand that never arrived. If that operand failed,
    // this node is a consequence rather than a cause and says nothing. Otherwise it is either on a cycle, which is
    // reported, or only waiting on one, which is a consequence of the cycle and also says nothing.
    private static void ReportWhatCouldNotBeOrdered(
        List<ExpressionDraft> remaining,
        List<DraftProblem> found,
        HashSet<string> unbuildable)
    {
        bool spread;
        do
        {
            spread = false;
            foreach (var draft in remaining.Where(d => ! unbuildable.Contains(d.Id)))
            {
                if (! draft.OperandIds.Any(id => unbuildable.Contains(id!))) continue;

                unbuildable.Add(draft.Id);
                spread = true;
            }
        }
        while (spread);

        var waiting = remaining.Where(d => ! unbuildable.Contains(d.Id)).ToDictionary(d => d.Id);

        foreach (var draft in waiting.Values.Where(d => ReachesItself(d, waiting)))
        {
            found.Add(new DraftProblem(
                DraftProblemKind.CircularReference,
                draft.Id,
                "This node is reached from its own operands."));
        }
    }

    /// <summary>Whether <paramref name="start"/> is reached by following operands among <paramref name="waiting"/>.</summary>
    private static bool ReachesItself(ExpressionDraft start, IReadOnlyDictionary<string, ExpressionDraft> waiting)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var next = new Stack<string>(start.OperandIds.Select(id => id!));

        while (next.Count > 0)
        {
            var id = next.Pop();
            if (id == start.Id) return true;
            if (! seen.Add(id) || ! waiting.TryGetValue(id, out var node)) continue;

            foreach (var operand in node.OperandIds) next.Push(operand!);
        }

        return false;
    }

    private static IExpression Construct(ExpressionDraft draft, INodeResolver resolve) => draft.Type switch
    {
        ExpressionDraftType.Variable => BuildVariable(draft),

        { } type when FixedKind(type) is { } kind => Fixed(draft, kind),

        ExpressionDraftType.Sum => ExpressionFactory.FromSnapshot(Nary(draft, NaryExpressionType.Sum), resolve),
        ExpressionDraftType.Product => ExpressionFactory.FromSnapshot(Nary(draft, NaryExpressionType.Product), resolve),

        ExpressionDraftType.Quotient => ExpressionFactory.FromSnapshot(
            new BinaryExpressionSnapshot(
                BinaryExpressionType.Quotient,
                draft.Id,
                draft.OperandIds[0]!,
                draft.OperandIds[1]!,
                draft.UncertaintyCorrelation,
                Stated(draft.Name)),
            resolve),

        ExpressionDraftType.Negated => Unary(draft, UnaryExpressionType.Negated, resolve),
        ExpressionDraftType.Reciprocal => Unary(draft, UnaryExpressionType.Reciprocal, resolve),
        ExpressionDraftType.Sqrt => Unary(draft, UnaryExpressionType.Sqrt, resolve),
        ExpressionDraftType.Exponential => Unary(draft, UnaryExpressionType.Exponential, resolve),
        ExpressionDraftType.NaturalLog => Unary(draft, UnaryExpressionType.NaturalLog, resolve),

        _ => throw new ArgumentOutOfRangeException(
            nameof(draft), draft.Type, "Unknown kind of expression draft."),
    };

    private static Variable BuildVariable(ExpressionDraft draft) =>
        Variable.FromSnapshot(
            new VariableSnapshot(
                draft.Id,
                draft.Name!,
                draft.Dimensionality!.Value.GetSnapshot(),
                draft.Value?.GetSnapshot(),
                draft.Provenance?.GetSnapshot()));

    // A scalar reads neither a name nor a provenance, so neither is passed on.
    private static IExpression Fixed(ExpressionDraft draft, FixedExpressionType kind) =>
        ExpressionFactory.FromSnapshot(
            new FixedExpressionSnapshot(
                kind,
                draft.Id,
                Stated(NameRead(draft)),
                draft.Value!.GetSnapshot(),
                draft.Type!.Value.ReadsOnlyItsValue() ? null : draft.Provenance?.GetSnapshot()));

    private static NaryExpressionSnapshot Nary(ExpressionDraft draft, NaryExpressionType type) =>
        new(type, draft.Id, [.. draft.OperandIds.Select(id => id!)], draft.UncertaintyCorrelation, Stated(draft.Name));

    private static IExpression Unary(ExpressionDraft draft, UnaryExpressionType type, INodeResolver resolve) =>
        ExpressionFactory.FromSnapshot(
            new UnaryExpressionSnapshot(type, draft.Id, draft.OperandIds[0]!, Stated(draft.Name)),
            resolve);

    private List<IBinaryOperator> BuildRelationships(
        HashSet<string> expressionIds,
        Resolved built,
        List<DraftProblem> found,
        HashSet<string> unbuildable)
    {
        var operators = new List<IBinaryOperator>();

        foreach (var draft in _relationships)
        {
            if (draft.Type is not { } type)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.TypeNotChosen, draft.Id, "No kind of relationship has been chosen."));
                continue;
            }

            if (NameProblem(draft.Name, requiredOf: null, draft.Id) is { } badName)
            {
                found.Add(badName);
                continue;
            }

            if (! SideIsReady(draft.LhsId, expressionIds, built, unbuildable, draft.Id, "left", found)) continue;
            if (! SideIsReady(draft.RhsId, expressionIds, built, unbuildable, draft.Id, "right", found)) continue;

            if (type is BinaryOperatorType.Equality && draft.Agreement is null)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.RelationshipRuleMissing,
                    draft.Id,
                    "An equality needs an agreement rule saying how strictly it reads equal."));
                continue;
            }

            if (type is BinaryOperatorType.SimpleComparison && draft.Rule is null)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.RelationshipRuleMissing,
                    draft.Id,
                    "A simple comparison needs the comparison rule it asserts."));
                continue;
            }

            // An equality can determine a value or not, and nothing about it says which, so the author must.
            if (type is BinaryOperatorType.Equality && draft.SolvingRole is null)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.RelationshipRuleMissing,
                    draft.Id,
                    "An equality needs a solving role saying what it does to the problem."));
                continue;
            }

            // Every other kind is a requirement. Stating another role is refused rather than ignored, so the
            // author learns it was not honored.
            if (type is not BinaryOperatorType.Equality && draft.SolvingRole is { } stated
                && stated is not SolvingRole.Requirement)
            {
                found.Add(new DraftProblem(
                    DraftProblemKind.RoleNotAllowed,
                    draft.Id,
                    $"Only an equality can have the role {stated}; this relationship is a requirement."));
                continue;
            }

            var role = draft.SolvingRole ?? SolvingRole.Requirement;

            try
            {
                operators.Add(BinaryOperatorFactory.FromSnapshot(
                    new BinaryOperatorSnapshot(
                        type,
                        draft.Id,
                        draft.LhsId!,
                        draft.RhsId!,
                        role,
                        draft.Agreement,
                        draft.Rule,
                        Stated(draft.Name),
                        draft.Description,
                        draft.Provenance?.GetSnapshot()),
                    built));
            }
            catch (Exception e)
            {
                found.Add(new DraftProblem(DraftProblemKind.DomainRule, draft.Id, e.Message));
            }
        }

        return operators;
    }

    private static bool SideIsReady(
        string? operandId,
        HashSet<string> expressionIds,
        Resolved built,
        HashSet<string> unbuildable,
        string relationshipId,
        string side,
        List<DraftProblem> found)
    {
        if (string.IsNullOrWhiteSpace(operandId))
        {
            found.Add(new DraftProblem(
                DraftProblemKind.OperandMissing, relationshipId, $"The {side} side is empty."));
            return false;
        }

        if (built.Holds(operandId)) return true;

        // Silent where the operand is a node that already reported a problem of its own.
        if (! unbuildable.Contains(operandId) && ! expressionIds.Contains(operandId))
        {
            found.Add(new DraftProblem(
                DraftProblemKind.ReferenceNotFound,
                relationshipId,
                $"The {side} side names id {operandId}, which no node in the draft has."));
        }

        return false;
    }

    private static string NewId() => Guid.NewGuid().ToString();

    /// <summary>What has been constructed so far, and the resolver the factories look operands up through.</summary>
    private sealed class Resolved : INodeResolver
    {
        private readonly Dictionary<string, IExpression> _byId = [];

        internal IEnumerable<IExpression> Expressions => _byId.Values;

        internal bool Holds(string id) => _byId.ContainsKey(id);

        internal void Add(IExpression expression) => _byId[expression.Id] = expression;

        public TNode Resolve<TNode>(string id) where TNode : class, IIdentified =>
            _byId.TryGetValue(id, out var node) && node is TNode typed
                ? typed
                : throw new KeyNotFoundException($"No built node has id {id}.");
    }
}
