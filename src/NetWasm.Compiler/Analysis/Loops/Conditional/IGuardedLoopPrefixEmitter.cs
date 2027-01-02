// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IGuardedLoopPrefixEmitter
{
    // The code ahead of the loop's entry jump: the vector loop, behind its entry checks. locals ends with the preparation's. depth is the
    // stack it takes beyond the method's.
    List<CilInstruction> Emit(
        ConditionalLoop loop,
        GuardedBody body,
        ImmutableArray<CliValueKind>.Builder locals,
        ImmutableArray<CliTypeIdentity>.Builder localTypes,
        out int depth);
}
