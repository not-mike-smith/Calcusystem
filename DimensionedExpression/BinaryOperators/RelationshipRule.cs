using Calcusystem.DimensionedExpression.Interfaces;

namespace Calcusystem.DimensionedExpression.BinaryOperators;

/// <summary>The rule for which two expressions a relationship can relate: those of one dimensionality.</summary>
public static class RelationshipRule
{
    /// <summary>Why no relationship can hold these two sides, or null if one can.</summary>
    /// <remarks>Needs no values, so it answers for expressions that are not fully described.</remarks>
    public static string? Problem(IExpression lhs, IExpression rhs) =>
        lhs.Dimensionality == rhs.Dimensionality
            ? null
            : $"It compares {lhs.Dimensionality} with {rhs.Dimensionality}.";
}
