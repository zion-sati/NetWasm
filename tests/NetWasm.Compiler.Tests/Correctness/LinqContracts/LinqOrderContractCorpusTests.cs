// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Each source, chain of operators and end, written out as its own query, over no element, one that passes no test, and
// several: every read of the source, lambda call, step of an iterator and disposal comes when it does on desktop .NET,
// with the same result, and First on nothing throws.
public sealed class LinqOrderContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void EveryReadCallAndResultComesInDesktopsOrder() => runner.Run(LinqContractFixture.Create("Order", Cases()));

    private static string Cases()
    {
        var queries =
            from source in LinqParts.Sources
            from chain in LinqParts.Chains
            from end in LinqParts.Ends
            let name = $"{source.Name}{chain.Name}{end.Name}"
            select $$"""
                    public static void {{name}}() => Over(static data => Q{{name}}(data, 4));
                    private static void Q{{name}}(int[] data, int limit) { {{end.Put(chain.Put(source.Text))}} }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Order;

            public static class Cases
            {
                private static void Over(Action<int[]> query)
                {
                    foreach (var data in (int[][])[[], [2], [2, 5, 4, 7, 9, 3, 8]])
                    {
                        try { query(data); }
                        catch (InvalidOperationException exception) { Log.Raised(exception); }
                    }
                }

            {{string.Join("\n", queries)}}
            }
            """;
    }
}
