// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldLastCompilationInputReader(HeldCompile held) : ILastCompilationInputReader
{
    private readonly HeldCompile _held = held ?? throw new ArgumentNullException(nameof(held));

    public LastCompilationInputs? Read(CompilerOptions options) => _held.Inputs;
}
