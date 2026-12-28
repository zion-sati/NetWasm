// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

// Notes what it is asked for and reaches nothing.
internal sealed class AskedStructComparisons : IStructComparisonReacher
{
    public List<(MethodInstanceModel Method, CliTypeIdentity Receiver)> Asked { get; } = [];

    public void Reach(ReachabilitySession session, MethodInstanceModel method, CliTypeIdentity receiver) => Asked.Add((method, receiver));
}
