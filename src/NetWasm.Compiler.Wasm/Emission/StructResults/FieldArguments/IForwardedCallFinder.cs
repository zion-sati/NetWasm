// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IForwardedCallFinder
{
    // The call that takes the whole load at the index as a struct argument passed by its fields, through instructions that
    // neither branch, call nor collect; or null.
    ForwardedCall? Find(ImmutableArray<CilInstruction> instructions, int index);
}
