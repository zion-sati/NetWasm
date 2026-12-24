// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

// A snapshot saves an instance the work of setup, which grows with the types it registers, and costs it about the same in
// any program: an engine that maps the module's memory copies each page the program first writes, where it would have
// handed out a zero page. A program with few types loses more than it saves.
internal sealed class StartupSnapshotSelector : IStartupSnapshotSelector
{
    private const int FewestTypes = 150;

    public bool Selects(StartupSnapshotPolicy policy, int registeredTypes) => policy switch
    {
        StartupSnapshotPolicy.Disabled => false,
        StartupSnapshotPolicy.WorthwhileRuntimeSetup => registeredTypes >= FewestTypes,
        StartupSnapshotPolicy.RuntimeSetup => true,
        _ => throw new ArgumentOutOfRangeException(nameof(policy)),
    };
}
