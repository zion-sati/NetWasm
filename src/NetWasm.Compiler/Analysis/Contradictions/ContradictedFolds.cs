// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Contradictions;

// The types whose comparisons an analysis folded for good and which its program could make after all
// (TypeSwitches.KeptFoldVerifier). An analysis that knows them from the start folds none of those comparisons.
internal sealed class ContradictedFolds
{
    public HashSet<CliTypeIdentity> Types { get; } = [];
}
