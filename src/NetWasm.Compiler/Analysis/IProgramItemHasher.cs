// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal interface IProgramItemHasher
{
    // One thing a method adds to the program (IMethodContributionItemReader), by its kind and name.
    InputFingerprint Hash(int kind, string name);
}
