// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes the program a compile analyzed for the next compile, which then analyzes only the methods edited since.</summary>
internal interface IKeptProgramRecorder
{
    // Empty where the next compile cannot start from it.
    ImmutableArray<ReadOnlyMemory<byte>> Record(CompilerOptions options, ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics);
}
