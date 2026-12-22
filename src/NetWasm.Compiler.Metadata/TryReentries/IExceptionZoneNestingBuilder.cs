// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface IExceptionZoneNestingBuilder
{
    // The nesting of the regions' zones around the instructions, or null when two zones overlap without nesting (invalid
    // IL, which validation rejects later).
    ExceptionZoneNesting? Build(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions);
}
