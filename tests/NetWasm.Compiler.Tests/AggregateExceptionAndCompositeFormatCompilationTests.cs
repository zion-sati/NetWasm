// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// AggregateException's messages, ToString, Flatten, Handle and GetBaseException, and CompositeFormat parsed, formatted
// into strings, spans and builders, with upstream's exception messages. Every expected value is what desktop .NET 11
// returns for the same source (it returns 42 there). ToString's class names are the types' own ToString, which is
// the full name with type names and an ID without them.
public sealed class AggregateExceptionAndCompositeFormatCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void BehavesAsDesktopDoes(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var result = executor.Execute(new CompilationScenario(
            "AggregateComposite", Source, "AggregateComposite.EntryPoint", optimize, target, 41, []));

        Assert.Equal(42, result);
    }

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Text;
        namespace AggregateComposite;
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var a = new InvalidOperationException("a");
                var b = new ArgumentException("b");
                if (new AggregateException().Message != "One or more errors occurred.") return 1;
                if (new AggregateException(new Exception("x")).Message != "One or more errors occurred. (x)") return 2;
                if (new AggregateException("outer", a, b).Message != "outer (a) (b)") return 3;
                if (new AggregateException("outer", new List<Exception>()).Message != "outer") return 4;
                var aggregate = typeof(AggregateException).ToString();
                var invalid = typeof(InvalidOperationException).ToString();
                if (new AggregateException("outer", a).ToString() !=
                    aggregate + ": outer (a)\n ---> " + invalid + ": a\n   --- End of inner exception stack trace ---")
                    return 5;
                if (new AggregateException("outer", a, b).ToString() !=
                    aggregate + ": outer (a) (b)\n ---> " + invalid + ": a\n   --- End of inner exception stack trace ---" +
                    "\n ---> (Inner Exception #1) " + typeof(ArgumentException).ToString() + ": b<---\n")
                    return 6;
                var nested = new AggregateException(new AggregateException(new Exception("p"), new Exception("q")), new Exception("r"));
                if (nested.Flatten().InnerExceptions.Count != 3 || nested.Flatten().Message != "One or more errors occurred. (r) (p) (q)") return 7;
                var single = new AggregateException(new AggregateException(b));
                if (!ReferenceEquals(single.GetBaseException(), b)) return 8;
                try
                {
                    new AggregateException(a, b).Handle(e => e is InvalidOperationException);
                    return 9;
                }
                catch (AggregateException e)
                {
                    if (e.InnerExceptions.Count != 1 || !ReferenceEquals(e.InnerExceptions[0], b)) return 10;
                    if (e.Message != "One or more errors occurred. (a) (b) (b)") return 11;
                }
                try
                {
                    _ = new AggregateException("n", a, null!);
                    return 12;
                }
                catch (ArgumentException e) when (e.GetType() == typeof(ArgumentException))
                {
                    if (e.Message != "An element of innerExceptions was null.") return 13;
                }
                if (new AggregateException("", new NullMessageException(), new Exception(""), new Exception("t")).Message != " () () (t)") return 27;
                var many = new Exception[8];
                var expected = "Several errors occurred while processing the batch.";
                for (var i = 0; i < many.Length; i++)
                {
                    many[i] = new Exception("worker " + i + " failed to process its part of the batch");
                    expected += " (worker " + i + " failed to process its part of the batch)";
                }
                if (new AggregateException("Several errors occurred while processing the batch.", many).Message != expected) return 28;
                var twelve = new Exception[12];
                for (var i = 0; i < twelve.Length; i++) twelve[i] = new Exception("e" + i);
                var twelveText = new AggregateException(twelve).ToString();
                if (!twelveText.Contains("\n ---> (Inner Exception #9) " + typeof(Exception).ToString() + ": e9<---\n") ||
                    !twelveText.EndsWith("\n ---> (Inner Exception #11) " + typeof(Exception).ToString() + ": e11<---\n")) return 29;

                var cf = CompositeFormat.Parse("{0}-{1,5}|{2:x}");
                if (cf.MinimumArgumentCount != 3 || cf.Format != "{0}-{1,5}|{2:x}") return 14;
                if (string.Format(CultureInfo.InvariantCulture, cf, 1, 2, 255) != "1-    2|ff") return 15;
                if (string.Format(null, CompositeFormat.Parse("{{x}} {0,-4}|"), "ab") != "{x} ab  |") return 16;
                try
                {
                    _ = string.Format(null, cf, 1);
                    return 17;
                }
                catch (FormatException e)
                {
                    if (e.Message != "Index (zero based) must be greater than or equal to zero and less than the size of the argument list.") return 18;
                }
                try
                {
                    _ = CompositeFormat.Parse("{");
                    return 19;
                }
                catch (FormatException e)
                {
                    if (e.Message != "Input string was not in a correct format. Failure to parse near offset 1. Format item ends prematurely.") return 20;
                }
                try
                {
                    _ = CompositeFormat.Parse("a}b");
                    return 21;
                }
                catch (FormatException e)
                {
                    if (e.Message != "Input string was not in a correct format. Failure to parse near offset 2. Unexpected closing brace without a corresponding opening brace.") return 22;
                }
                Span<char> dest = stackalloc char[32];
                if (!dest.TryWrite(CultureInfo.InvariantCulture, cf, out var written, 7, 8, 16) || written != 10 || !dest[..written].SequenceEqual("7-    8|10")) return 23;
                if (new StringBuilder("<").AppendFormat(null, CompositeFormat.Parse("{0}{0}"), 'z').ToString() != "<zz") return 24;
                if (CompositeFormat.Parse("plain").MinimumArgumentCount != 0 || string.Format(null, CompositeFormat.Parse("plain"), 1, 2) != "plain") return 25;
                if (string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse("{0:F2}|{1}|{2}|{3}"), 1.5, "s", (object?)null, true) != "1.50|s||True") return 26;
                return input + 1;
            }
        }
        public sealed class NullMessageException : Exception
        {
            public override string Message => null!;
        }
        """;
}
