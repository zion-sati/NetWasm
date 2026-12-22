// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface ICopyIdiomMatcher
{
    // The call that copies the elements `destination[j] = source[j]` stores from j, when the loop's body is that store.
    IdiomCall? Match(IdiomSite site);
}
