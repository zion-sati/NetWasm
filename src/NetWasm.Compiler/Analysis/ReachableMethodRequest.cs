// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis;

internal sealed record ReachableMethodRequest(MethodInstanceModel Method)
{
    public ImmutableStack<CompilerDependencyStep> DependencyPath { get; init; } = ImmutableStack<CompilerDependencyStep>.Empty;

    public CilMethodBody? RewrittenBody { get; init; }

    // Whether the rewritten body is the one an earlier compile settled on, which nothing optimizes again.
    public bool IsSettled { get; init; }

    // Whether no comparison with typeof in the body is left to decide, so none holds back what the code it guards adds.
    public bool ComparisonsAreDecided { get; init; }
}
