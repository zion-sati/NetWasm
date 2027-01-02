// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Finds a method's comparisons with typeof that are false in every run of the program, without those in code that one of them guards.</summary>
internal interface IFoldedComparisonFinder
{
    ImmutableArray<TypeSwitchGroup> Find(ReachableMethodAnalysis method);
}
