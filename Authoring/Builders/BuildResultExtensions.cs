using Calcusystem.Core.Either;
using Calcusystem.DimensionedExpression.Systems;

namespace Calcusystem.Authoring.Builders;

/// <summary>Reading the outcome of a build.</summary>
public static class BuildResultExtensions
{
    /// <summary>The built system, for a caller that would rather have an exception than handle a failure.</summary>
    /// <exception cref="ModelBuildException">The model did not build. The message lists every problem.</exception>
    public static ExpressionSystem ValueOrThrow(this Either<ExpressionSystem> built) =>
        built.Match(system => system, failure => throw new ModelBuildException(failure));
}
