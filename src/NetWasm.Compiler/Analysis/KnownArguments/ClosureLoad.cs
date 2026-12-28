// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The code that loads a closure: a local or an argument, then the fields that lead from one closure to the next.
internal sealed record ClosureLoad(int Start, ImmutableArray<CilInstruction> Parts)
{
    // How C# names the fields of a closure that keep its delegates.
    public const string DelegatePrefix = "<>9__";

    // The load that ends right before an instruction, past nops, or null when something else is there.
    public static ClosureLoad? Before(InstructionSequence sequence, int index)
    {
        var parts = ImmutableArray.CreateBuilder<CilInstruction>();
        var start = sequence.Previous(index);
        while (start >= 0 && sequence.Instructions[start].Operation == CilOperation.LoadField)
        {
            parts.Insert(0, sequence.Instructions[start]);
            start = sequence.Previous(start);
        }
        if (start < 0 || sequence.Instructions[start].Operation is not (CilOperation.LoadLocal or CilOperation.LoadArgument)) return null;
        parts.Insert(0, sequence.Instructions[start]);
        return new(start, parts.ToImmutable());
    }

    // Whether both load the same closure where nothing is written in between.
    public bool IsSameAs(ClosureLoad other) =>
        Parts.Select(static part => (part.Operation, part.Operand)).SequenceEqual(other.Parts.Select(static part => (part.Operation, part.Operand)));
}
