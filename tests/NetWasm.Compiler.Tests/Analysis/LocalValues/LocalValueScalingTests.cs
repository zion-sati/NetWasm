// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

// What the rules allocate counts their work the same on every machine: a body four times as long takes about four times as much, and
// one that is copied for each store it holds takes sixteen times.
public sealed class LocalValueScalingTests
{
    private const int Counter = 0;

    [Fact]
    public void WorkGrowsWithTheNumberOfCheckedStores()
    {
        var rule = LocalValueRulesFactory.CreateForCheckedCounters(Graphs, []);
        _ = Allocated(rule, 50);

        var few = Allocated(rule, 500);
        var many = Allocated(rule, 2000);

        Assert.True(many < few * 6, $"{few} bytes for 500 stores, {many} for 2,000");
    }

    private static long Allocated(IMethodRewriteRule rule, int stores)
    {
        var code = new IntegerCode();
        for (var store = 0; store < stores; store++) code.Load(Counter).Ld(1).Op(CilOperation.AddChecked).Store(Counter);
        var body = Ints(code.Op(CilOperation.Return));
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = rule.Rewrite(body);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
