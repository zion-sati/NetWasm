// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests;

/// <summary>Holds why each edit was compiled with the whole program.</summary>
internal sealed class WholeCompileRecorder : IWholeCompileReporter
{
    public List<EarlyCutoffEmission> Declined { get; } = [];

    public void Report(CompilerOptions options, CompilationInputs last, EarlyCutoffEmission declined) => Declined.Add(declined);
}
