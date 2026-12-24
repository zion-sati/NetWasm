// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal interface IMethodItemFingerprinter
{
    // The items the method adds to the program that the compile keeps, for a later edit to find them there.
    ImmutableArray<InputFingerprint> Fingerprint(ReachableMethodAnalysis analysis);
}
