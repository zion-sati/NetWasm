// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>The string literals of a kept program once some of its methods are edited.</summary>
internal interface IKeptStringPlanner
{
    // Blocked where the kept program cannot tell whether a string an edit removed is still the program's.
    CutoffFinding<ImmutableHashSet<string>> Plan(ReachableProgram program, EditedMethods edited);
}
