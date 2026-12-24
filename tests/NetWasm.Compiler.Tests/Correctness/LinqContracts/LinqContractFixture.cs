// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Turns a program of cases into a corpus fixture at the run's preset. A case is a `public static void Name()` of the
// program's Cases class, and what it does is what it logs: desktop .NET and NetWasm compare the log record by record,
// so which source read, lambda call, disposal and result came when, and which exception ended the case.
internal static partial class LinqContractFixture
{
    // O0 and None compile LINQ's size-optimized iterators, as Sdk.targets sets the switch. Those stop a query
    // elsewhere in places, on desktop .NET too, so desktop runs with the same setting: the program makes it.
    private const string SizeOptimizedLinq = "System.Linq.Enumerable.IsSizeOptimized";

    // Each input is a process of its own on both sides, so it runs several cases.
    private const int CasesPerInput = 20;

    // The programs pass nulls where a nullable program could not, and leave variables of the shared text unused.
    private const string Plain = "#nullable disable\n#pragma warning disable\n";

    public static CorpusFixture Create(string program, string cases)
    {
        var name = $"NetWasm.Correctness.LinqContracts.{program}";
        var sizeOptimized = TestOptimization.Default is FinalWasmOptimization.None or FinalWasmOptimization.O0;
        var methods = CaseMethod().Matches(cases).Select(static match => match.Groups[1].Value).ToArray();
        var arms = string.Join("\n",
            methods.Select(static (method, number) => $"                case {number}: Cases.{method}(); break;"));
        return new($"LinqContracts{program}", name, $$"""
            using System;

            namespace {{name}};

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    AppContext.SetSwitch("{{SizeOptimizedLinq}}", {{(sizeOptimized ? "true" : "false")}});
                    Log.Clear();
                    var end = Math.Min((input + 1) * {{CasesPerInput}}, {{methods.Length}});
                    for (var number = input * {{CasesPerInput}}; number < end; number++)
                    {
                        Log.Case = number;
                        try
                        {
                            RunCase(number);
                            Log.Ended();
                        }
                        catch (Exception exception)
                        {
                            Log.Raised(exception);
                        }
                    }
                    return input;
                }

                private static void RunCase(int number)
                {
                    switch (number)
                    {
            {{arms}}
                    }
                }

                public static int Trace() => Log.Count;
                public static int TraceCount() => Log.Count;
                public static int TraceKind(int index) => Log.Kind;
                public static int TraceEventId(int index) => Log.Id(index);
                public static int TracePayloadLow(int index) => (int)Log.Payload(index);
                public static int TracePayloadHigh(int index) => (int)(Log.Payload(index) >> 32);
            }
            """, [.. Enumerable.Range(0, (methods.Length + CasesPerInput - 1) / CasesPerInput)])
        {
            AdditionalSources = [new("Cases.cs", Plain + cases), new("Log.cs", Plain + LinqContractLog.Source)],
            UsesTypedTrace = true,
            ReportAllMismatches = true,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add(SizeOptimizedLinq, sizeOptimized),
            SameSourceReason = "Compare the order and results of LINQ and iterator queries with desktop .NET.",
        };
    }

    [GeneratedRegex(@"^ *public static void (\w+)\(\)", RegexOptions.Multiline)]
    private static partial Regex CaseMethod();
}
