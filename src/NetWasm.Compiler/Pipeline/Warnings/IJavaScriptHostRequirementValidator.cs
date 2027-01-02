// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

/// <summary>Fails a compile whose project allows no JavaScript interop without a JavaScript host.</summary>
internal interface IJavaScriptHostRequirementValidator
{
    void Validate(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation);
}
