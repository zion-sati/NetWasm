// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeComparisonBranchDecider
{
    // Lets the answer a comparison now pushes decide the branch that tests it, which becomes a br or goes, with the answer.
    void Decide(ImmutableArray<CilInstruction>.Builder instructions, TypeComparisonSite site);
}
