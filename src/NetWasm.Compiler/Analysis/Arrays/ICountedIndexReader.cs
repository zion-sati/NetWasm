// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An index read from an int local: the local's load at Load, and the constant the index adds to it.
internal sealed record CountedIndex(int Load, int Counter, int Offset);

internal interface ICountedIndexReader
{
    // The index the value that ends at end computes, read back through the values each instruction takes: the load of
    // a local alone, or that load and a constant of at most CountedIndexReader.MaximumOffset added or subtracted
    // (`i`, `i + k`, `i - k`, `k + i`), with no checked arithmetic. Null for any other value.
    CountedIndex? Read(
        ImmutableArray<CilInstruction> instructions, StackValueOrigins values, ValidatedControlFlowGraph controlFlow, int end);
}
