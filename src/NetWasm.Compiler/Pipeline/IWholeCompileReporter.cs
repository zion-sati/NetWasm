// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

/// <summary>Tells who waits for an edit why the whole application is compiled for it.</summary>
internal interface IWholeCompileReporter
{
    void Report(CompilerOptions options, CompilationInputs last, EarlyCutoffEmission declined);
}
