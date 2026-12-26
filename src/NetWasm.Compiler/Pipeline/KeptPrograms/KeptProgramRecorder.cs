// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramRecorder(
    IKeptProgramObstacleFinder obstacles,
    IKeptProgramSerializer programs,
    IKeptIdentityPlanner identities,
    IKeptIdentityWriter identityWriter,
    IKeptProgramWriterFactory writers,
    IKeepObstacleReader failures) : IKeptProgramRecorder
{
    private readonly IKeptProgramObstacleFinder _obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));
    private readonly IKeptProgramSerializer _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IKeptIdentityPlanner _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IKeptIdentityWriter _identityWriter = identityWriter ?? throw new ArgumentNullException(nameof(identityWriter));
    private readonly IKeptProgramWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));
    private readonly IKeepObstacleReader _failures = failures ?? throw new ArgumentNullException(nameof(failures));

    public ImmutableArray<ReadOnlyMemory<byte>> Record(CompilerOptions options, ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(intrinsics);
        if (_obstacles.Find(options) is not null) return [];
        // Without a program the next compile analyzes everything, so failing to keep one costs that alone.
        try
        {
            var pieces = _writers.Create();
            _programs.Serialize(program, intrinsics, pieces.Writer);
            _identityWriter.Write(_identities.Plan(program), pieces.Writer);
            return pieces.Finish();
        }
        catch (Exception exception) when (_failures.Read(exception) is not null)
        {
            return [];
        }
    }
}
