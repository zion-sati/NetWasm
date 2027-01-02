// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

/// <summary>Collects every warning of the methods a program reaches.</summary>
internal interface IProgramWarningCollector
{
    ImmutableArray<ProgramWarning> Collect(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation);
}
