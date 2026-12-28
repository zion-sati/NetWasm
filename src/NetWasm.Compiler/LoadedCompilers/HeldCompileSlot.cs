// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>What the loaded compiler holds between two requests.</summary>
internal sealed class HeldCompileSlot
{
    // The kept compile it read last. Each is read once.
    public Guid? Read { get; set; }

    public HeldCompile? Compile { get; set; }

    public HeldAssemblies Assemblies { get; set; } = new();

    // Those of the last compile, or of the one before it while that is not read.
    public HeldPlans? Plans { get; set; }

    public HeldFunctionIndices? Functions { get; set; }

    public HeldInputs Inputs { get; } = new();
}
