// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones program has no link step: its module is linked with its native libraries and optimized here.
internal sealed class BarebonesModuleFinisher(IBarebonesLibraryLinker libraries, IBarebonesModuleOptimizer optimizer) : IEmittedModuleFinisher
{
    private readonly IBarebonesLibraryLinker _libraries = libraries ?? throw new ArgumentNullException(nameof(libraries));
    private readonly IBarebonesModuleOptimizer _optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));

    public byte[] Finish(CompilationRun run, WasmModuleEmissionResult emitted, byte[] module)
    {
        ArgumentNullException.ThrowIfNull(run);
        run.Stage = "native library linking";
        var linked = _libraries.Link(emitted, run.Options);
        run.Stage = "barebones optimization";
        return _optimizer.Optimize(linked, run.Options, emitted.BarebonesExceptions);
    }
}
