// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

/// <summary>The kinds of program items beside those a method adds by itself (IMethodContributionItemReader numbers them).</summary>
internal static class ProgramItemKinds
{
    // A method the program has whose body the receiver flow never followed.
    public const int Unfollowed = 23;
}
