// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IExactArrayStateSolver
{
    // Whether each stack slot holds an array whose element type is exact, on every path to each instruction, by the
    // instruction's index; null for one control never reaches. The entry stacks give each reachable instruction's stack.
    bool[]?[] Solve(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType);
}
