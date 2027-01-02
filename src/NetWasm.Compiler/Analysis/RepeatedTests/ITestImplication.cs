// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.RepeatedTests;

internal interface ITestImplication
{
    // Whether a branch is taken when an earlier branch on the same values, left or right alike, went the way it did; null
    // where that does not say.
    bool? Decide(BranchOrder earlier, bool earlierTaken, BranchOrder later);
}
