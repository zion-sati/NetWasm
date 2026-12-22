// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredSourceIndexer
{
    // The index of the source instructions; fails when their offsets do not strictly ascend or an instruction ends before
    // it starts.
    StructuredSourceIndex Index(ImmutableArray<CilInstruction> source);
}
