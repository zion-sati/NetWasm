// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Bodies after the rules, in their order.
internal sealed class RewrittenBodyReader(IMethodBodyReader bodies, ImmutableArray<IMethodRewriteRule> rules) : IMethodBodyReader
{
    private readonly IMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => Rewrite(_bodies.ReadMethodBody(method));

    public CilMethodBody ReadMethodBody(MethodInstanceModel method) => Rewrite(_bodies.ReadMethodBody(method));

    private CilMethodBody Rewrite(CilMethodBody body) => rules.Aggregate(body, static (read, rule) => rule.Rewrite(read));
}
