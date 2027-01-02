// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>A program as it is written, in pieces of which none holds all of a large one's.</summary>
internal interface IKeptProgramPieces
{
    KeptProgramWriter Writer { get; }

    // Everything written, once nothing more is.
    ImmutableArray<ReadOnlyMemory<byte>> Finish();
}
