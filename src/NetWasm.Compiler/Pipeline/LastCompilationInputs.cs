// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

/// <summary>The inputs of the last compile kept in a directory, or none where it keeps none yet.</summary>
internal sealed record LastCompilationInputs(string Directory, CompilationInputs Inputs)
{
    // The compile they are of.
    public Guid Compile { get; init; }
}
