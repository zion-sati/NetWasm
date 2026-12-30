// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Runs a rule on a method with a loop that tests its counter without a sign, as over an array's enumerator, whose Current tests the
// counter again.
internal sealed class UnsignedLoopRule(IUnsignedLoopTestFinder tests, IMethodRewriteRule rule) : IMethodRewriteRule
{
    private readonly IUnsignedLoopTestFinder _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IMethodRewriteRule _rule = rule ?? throw new ArgumentNullException(nameof(rule));

    public CilMethodBody Rewrite(CilMethodBody body) => _tests.Find(body).Count == 0 ? body : _rule.Rewrite(body);
}
