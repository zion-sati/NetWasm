// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IStoringLocalFinder
{
    // The stloc offset when the whole load at the index goes, past nops, to a value local of the argument's type that is
    // neither in lanes nor promoted; or null.
    int? Find(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity type,
        IReadOnlySet<int> laneLocals);
}
