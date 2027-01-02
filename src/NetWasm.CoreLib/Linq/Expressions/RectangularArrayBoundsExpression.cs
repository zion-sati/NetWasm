// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.ObjectModel;
using System.Linq.Expressions.Interpreter;

namespace System.Linq.Expressions
{
    // NewArrayBounds of an array type of several dimensions, which the node has as a type argument so that the program keeps
    // that array type and no other. C# builds `new int[a, b]` as Expression.NewArrayBounds(typeof(int), a, b); the compiler
    // makes it a call of Create<int[,]>.
    internal sealed class RectangularArrayBoundsExpression<TArray> : NewArrayBoundsExpression
    {
        internal RectangularArrayBoundsExpression(ReadOnlyCollection<Expression> bounds)
            : base(typeof(TArray), bounds)
        {
        }

        internal override Instruction CreateInstruction() => new NewRectangularArrayInstruction<TArray>(Expressions.Count);

        internal override NewArrayExpression WithBounds(NewArrayExpression updated) =>
            updated.Expressions.Count == Expressions.Count ? new RectangularArrayBoundsExpression<TArray>(updated.Expressions) : updated;
    }

    internal static class RectangularArrayBounds
    {
        // The public factory validates the bounds.
        internal static NewArrayExpression Create<TArray>(Type type, Expression[] bounds) =>
            new RectangularArrayBoundsExpression<TArray>(Expression.NewArrayBounds(type, bounds).Expressions);
    }
}
