// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The inputs the loaded compiler kept last, which are what the next edit reads. None before it kept any.</summary>
internal sealed class HeldInputs
{
    public LastCompilationInputs? Last { get; set; }
}
