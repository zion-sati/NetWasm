// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.

namespace System.Linq.Expressions.Interpreter
{
    internal abstract class Instruction
    {
        internal virtual int ConsumedStack => 0;

        internal virtual int ProducedStack => 0;

        internal abstract int Run(InterpretedFrame frame);
    }

    internal readonly struct RuntimeLabel(int index, int continuationStackDepth, int stackDepth)
    {
        internal int Index { get; } = index;

        internal int StackDepth { get; } = stackDepth;

        internal int ContinuationStackDepth { get; } = continuationStackDepth;
    }

    internal readonly struct InstructionArray(
        Instruction[] instructions,
        int maxStackDepth,
        int maxContinuationDepth,
        RuntimeLabel[] labels)
    {
        internal Instruction[] Instructions { get; } = instructions;

        internal int MaxStackDepth { get; } = maxStackDepth;

        internal int MaxContinuationDepth { get; } = maxContinuationDepth;

        internal RuntimeLabel[] Labels { get; } = labels;
    }
}
