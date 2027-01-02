// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class PlacedProgram(CompilerProgram program, IDisposable? hold) : IDisposable
{
    public CompilerProgram Program { get; } = program ?? throw new ArgumentNullException(nameof(program));

    public void Dispose() => hold?.Dispose();
}
