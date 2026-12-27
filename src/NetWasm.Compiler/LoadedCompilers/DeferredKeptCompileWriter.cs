// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class DeferredKeptCompileWriter(IKeptCompileWriter files, WorkAfterAnswer work) : IKeptCompileWriter
{
    private readonly IKeptCompileWriter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));

    public void Write(string directory, Func<UnitKeptCompile> compile) => _work.Steps.Enqueue(() => _files.Write(directory, compile));
}
