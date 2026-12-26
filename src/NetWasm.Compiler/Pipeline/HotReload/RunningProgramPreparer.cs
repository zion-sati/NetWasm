// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The running program may have an instance or a Type object of any of its types, so the new one has them all.
internal sealed class RunningProgramPreparer(IRunningProgramReader programs) : IRunningProgramPreparer
{
    private readonly IRunningProgramReader _programs = programs ?? throw new ArgumentNullException(nameof(programs));

    public CutoffFinding<CompilationPreparation> Prepare(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            if (!_programs.Read(request).Holds(out var running, out var obstacle)) return CutoffFinding<CompilationPreparation>.Blocked(obstacle);
            return request.Preparation with
            {
                Running = running,
                Numbers = running.Numbers,
                ReachabilityRoots = request.Preparation.ReachabilityRoots with
                {
                    AllocatedTypes = running.AllocatedTypes,
                    RuntimeTypes = running.RuntimeTypes,
                    CallableMethods = running.CallableMethods,
                },
            };
        }
        catch (InvalidDataException damaged)
        {
            return CutoffFinding<CompilationPreparation>.Blocked($"the kept compile is damaged: {damaged}");
        }
    }
}
