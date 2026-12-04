namespace Calcusystem.Authoring.Builders;

/// <summary>
/// An expression a <see cref="ModelBuilder"/> has added to its model. Pass it as an operand to the same builder.
/// </summary>
/// <remarks>
/// It has no value and no dimensionality, because the expression does not exist until the model is built. Find
/// the built one by name: <c>system.Find("F")</c>.
/// </remarks>
public sealed record ExpressionReceipt
{
    internal ExpressionReceipt(ModelBuilder builder, string id, string label)
    {
        Builder = builder;
        Id = id;
        Label = label;
    }

    internal ModelBuilder Builder { get; }

    internal string Id { get; }

    /// <summary>What this expression is called where it is an operand: its name, or its kind and operands.</summary>
    /// <remarks>Operands too long to show are left out, as in <c>Sum(…)</c>.</remarks>
    internal string Label { get; }

    /// <summary>The expression's name, or its kind and operands if it has none, such as <c>Sum(L, m)</c>.</summary>
    public override string ToString() => Label;
}
