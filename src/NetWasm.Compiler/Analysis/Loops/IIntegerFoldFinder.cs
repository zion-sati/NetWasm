// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IIntegerFoldFinder
{
    // The statements `ldloc s; e; op; stloc s` whose accumulator s, an integer
    // local the loop owns, the body reads and writes nowhere else, and whose
    // expression e pushes one value without reaching beneath it to s. The
    // method never takes s's address: a ref, span or pointer to it would see
    // the split accumulators.
    IntegerFold[] Find(ImmutableArray<CilInstruction> body, ImmutableArray<CilInstruction> method,
        ImmutableArray<CliValueKind> locals, Func<int, bool> owned);
}
