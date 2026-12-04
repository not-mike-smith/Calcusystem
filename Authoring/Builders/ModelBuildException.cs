using Calcusystem.Authoring.Drafts;
using Calcusystem.Core.Either;

namespace Calcusystem.Authoring.Builders;

/// <summary>A model did not build, and the caller asked for an exception instead of a failure.</summary>
/// <remarks>The message lists every problem, one to a line.</remarks>
public sealed class ModelBuildException : Exception
{
    internal ModelBuildException(Failure failure) : this(failure, ProblemsIn(failure)) { }

    private ModelBuildException(Failure failure, IReadOnlyList<DraftProblem> problems)
        : base(string.Join(Environment.NewLine, [failure.Message, .. problems.Select(p => $"- {p.Message}")])) =>
        Problems = problems;

    /// <summary>Everything that stopped the model building. Empty if the failure carried no draft problems.</summary>
    public IReadOnlyList<DraftProblem> Problems { get; }

    private static IReadOnlyList<DraftProblem> ProblemsIn(Failure failure) =>
        failure is Failure<IReadOnlyList<DraftProblem>> detailed ? detailed.Detail : [];
}
