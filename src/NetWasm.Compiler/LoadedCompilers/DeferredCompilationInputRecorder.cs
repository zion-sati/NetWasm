// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class DeferredCompilationInputRecorder(ICompilationInputRecorder files, WorkAfterAnswer work) : ICompilationInputRecorder
{
    private readonly ICompilationInputRecorder _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));

    public void Record(CompilationInputObservation observation, FrozenDictionary<string, ImmutableArray<SuspensionPoint>> suspensions) =>
        _work.Steps.Enqueue(() => _files.Record(observation, suspensions));

    public void Record(CompilationInputObservation? observation, ReachableProgram program) =>
        _work.Steps.Enqueue(() => _files.Record(observation, program));
}
