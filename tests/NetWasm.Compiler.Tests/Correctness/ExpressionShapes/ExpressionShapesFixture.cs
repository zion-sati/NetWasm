// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Turns a program of cases into a corpus fixture at the run's preset. A case is a `public static object Name()` of the
// program's Cases class that builds, compiles and runs expression trees; desktop .NET and NetWasm compare its result,
// the steps it noted on the way, or the exception that ended it.
internal static partial class ExpressionShapesFixture
{
    // Each input is a process of its own on both sides, so it runs several cases.
    private const int CasesPerInput = 20;

    private const string Plain = "#nullable disable\n#pragma warning disable\n";

    public static CorpusFixture Create(string program, string cases)
    {
        var name = $"NetWasm.Correctness.ExpressionShapes.{program}";
        var methods = CaseMethod().Matches(cases).Select(static match => match.Groups[1].Value).ToArray();
        var arms = string.Join("\n",
            methods.Select(static (method, number) => $"            case {number}: return Cases.{method}();"));
        return new($"ExpressionShapes{program}", name, $$"""
            using System;

            namespace {{name}};

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    Log.Clear();
                    var end = Math.Min((input + 1) * {{CasesPerInput}}, {{methods.Length}});
                    for (var number = input * {{CasesPerInput}}; number < end; number++)
                    {
                        Log.Case = number;
                        try
                        {
                            Log.Result(RunCase(number));
                        }
                        catch (Exception exception)
                        {
                            Log.Raised(exception);
                        }
                    }
                    return input;
                }

                private static object RunCase(int number)
                {
                    switch (number)
                    {
            {{arms}}
                        default: throw new ArgumentOutOfRangeException();
                    }
                }

                public static int Trace() => Log.Count;
                public static int TraceCount() => Log.Count;
                public static int TraceKind(int index) => 1;
                public static int TraceEventId(int index) => Log.Id(index);
                public static int TracePayloadLow(int index) => (int)Log.Payload(index);
                public static int TracePayloadHigh(int index) => (int)(Log.Payload(index) >> 32);
            }
            """, [.. Enumerable.Range(0, (methods.Length + CasesPerInput - 1) / CasesPerInput)])
        {
            AdditionalSources =
            [
                new("Cases.cs", $"{Plain}{Usings}\nnamespace {name};\n\npublic static partial class Cases\n{{\n{cases}\n}}\n"),
                new("Log.cs", $"{Plain}{Usings}\nnamespace {name};\n\n{ExpressionShapesLog.Source}"),
            ],
            UsesTypedTrace = true,
            ReportAllMismatches = true,
            SameSourceReason = "Compare compiled expression trees' results and exceptions with desktop .NET.",
        };
    }

    private const string Usings =
        "using System;\nusing System.Collections.Generic;\nusing System.Linq.Expressions;\nusing System.Reflection;\n" +
        "using System.Runtime.CompilerServices;\nusing System.Runtime.Intrinsics;\n";

    [GeneratedRegex(@"^ *public static object (\w+)\(\)", RegexOptions.Multiline)]
    private static partial Regex CaseMethod();
}
