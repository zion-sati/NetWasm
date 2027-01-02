// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IConstructionExpander
{
    // The newobj as the creation of the object and a call of its constructor, which can be inlined: the arguments go to
    // locals of their own, numbered from firstLocal, the object is created and the constructor called on it with them, and
    // the object is left on the stack.
    ExpandedConstruction Expand(CilInstruction construction, MethodInstanceModel constructor, int firstLocal);
}

// What a newobj became, the constructor call's place in it, and the types of the locals it takes.
internal sealed record ExpandedConstruction(List<CilInstruction> Instructions, int Call, ImmutableArray<CliTypeIdentity> Locals);
