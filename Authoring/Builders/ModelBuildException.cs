using Calcusystem.Authoring.Drafts;
using Calcusystem.Core.Either;

namespace Calcusystem.Authoring.Builders;

/// <summary>A model did not build, and the caller asked for an exception instead of a failure.</summary>
/// <remarks>The message lists every problem, one to a line.</remarks>
public sealed class ModelBuildException : Exception
{
    internal ModelBuildException(Failure failure) : base(failure.Message) => throw new NotImplementedException();

    /// <summary>Everything that stopped the model building. Empty if the failure carried no draft problems.</summary>
    public IReadOnlyList<DraftProblem> Problems { get; } = [];
}
