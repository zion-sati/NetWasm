// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Copies of callees for the enum and bool constants they test: every StringComparison overload with each of its six
// values and an undefined one (which throws), Split with each StringSplitOptions combination, and helpers over an enum
// switch (each member, a value with no case, a [NoInlining] one), a [Flags] enum (unions, a bit no member has), bools, a signed byte enum
// with a negative member, a byte enum with a member past 127, a 64-bit enum (no copies), a callee that stores to its
// parameter first, a constant passed on, and recursions that fold their constant into the next call. At every preset
// against desktop. Culture comparisons stay where ICU and ordinal agree (ASCII equality and prefixes, case-insensitive
// matches), and Compare is read by its sign.
public sealed class KnownConstantCopyCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ConstantCopiesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "KnownConstantCopyCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.KnownConstants",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.KnownConstants;

            public enum Mode { Add, Subtract, Multiply, Divide, Negate }

            [Flags]
            public enum Options { None = 0, Trim = 1, Upper = 2, Twice = 4 }

            public enum Delta : sbyte { Down = -1, Same = 0, Up = 1 }

            public enum Level : byte { Low = 1, High = 200 }

            public enum Wide : long { Near = 1, Far = 1L << 40 }

            public static class EntryPoint
            {
                private static int _hash;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                private static void Mix(bool value) => Mix(value ? 1 : 0);

                private static void Mix(string value)
                {
                    Mix(value.Length);
                    foreach (var character in value) Mix(character);
                }

                private static int Apply(Mode mode, int a, int b)
                {
                    switch (mode)
                    {
                        case Mode.Add: return a + b;
                        case Mode.Subtract: return a - b;
                        case Mode.Multiply: return a * b;
                        case Mode.Divide: return a / b;
                        case Mode.Negate: return -a;
                        default: return 1000 + (int)mode;
                    }
                }

                private static int Twice(Mode mode, int a) => Apply(mode, a, a) + Apply(mode, a, 1);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Opaque(Mode mode, string? text) => mode switch
                {
                    Mode.Add => (text ?? "none").Length,
                    Mode.Negate => -(text?.Length ?? 7),
                    _ => throw new ArgumentOutOfRangeException(nameof(mode)),
                };

                private static int Normalized(Mode mode, int a)
                {
                    if (a < 2) mode = Mode.Negate;
                    return Apply(mode, a, 3);
                }

                private static string Shape(string text, Options options)
                {
                    if ((options & Options.Trim) != 0) text = text.Trim();
                    if ((options & Options.Upper) == Options.Upper) text = text.ToUpperInvariant();
                    if (options.HasFlag(Options.Twice)) text += text;
                    return options == Options.None ? "<" + text + ">" : text;
                }

                private static int Pick(bool fast, int x) => fast ? x * 2 : x + 1;

                private static int Step(Delta delta, int x) => delta switch
                {
                    Delta.Down => x - 1,
                    Delta.Up => x + 1,
                    _ => x,
                };

                private static int Scale(Level level, int x) => level == Level.High ? x * 2 : level > Level.Low ? -x : x;

                private static int Far(Wide wide, int x) => wide == Wide.Far ? x << 1 : x;

                private static int Walk(Mode mode, int n) =>
                    n <= 0 ? (int)mode : Walk(mode + 1, n - 1) * 3 + (mode == Mode.Multiply ? 1 : 0);

                private static int Flip(bool b, int n) => n <= 0 ? (b ? 1 : 0) : Flip(!b, n - 1) * 2 + (b ? 1 : 0);

                private static void Comparisons(string left, string right, StringComparison comparison)
                {
                    try
                    {
                        Mix(string.Equals(left, right, comparison));
                        Mix(left.Equals(right, comparison));
                        Mix(left.StartsWith("ab", comparison));
                        Mix(left.EndsWith(right.Substring(1), comparison));
                        Mix(left.IndexOf("c", comparison));
                        Mix(left.Contains("BC", comparison));
                        Mix(Math.Sign(string.Compare(left, left + "z", comparison)));
                        Mix(left.Replace("b", "x", comparison).Length);
                    }
                    catch (ArgumentException error)
                    {
                        Mix(error.ParamName?.Length ?? -1);
                    }
                }

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    var lower = "abc" + input;
                    var upper = "ABC" + input;

                    Comparisons(lower, upper, StringComparison.CurrentCulture);
                    Comparisons(lower, upper, StringComparison.CurrentCultureIgnoreCase);
                    Comparisons(lower, upper, StringComparison.InvariantCulture);
                    Comparisons(lower, upper, StringComparison.InvariantCultureIgnoreCase);
                    Comparisons(lower, upper, StringComparison.Ordinal);
                    Comparisons(lower, upper, StringComparison.OrdinalIgnoreCase);
                    Comparisons(lower, lower, StringComparison.Ordinal);
                    Comparisons(lower, upper, (StringComparison)7);
                    Mix(string.Equals(lower, upper, StringComparison.Ordinal));
                    Mix(string.Equals(lower, upper, StringComparison.OrdinalIgnoreCase));
                    Mix(lower.StartsWith("AB", StringComparison.OrdinalIgnoreCase));
                    Mix(lower.EndsWith(input.ToString(), StringComparison.Ordinal));
                    Mix(string.Compare(lower, upper, StringComparison.OrdinalIgnoreCase));
                    Mix(lower.IndexOf("C", StringComparison.OrdinalIgnoreCase));
                    try
                    {
                        Mix(string.Equals(lower, upper, (StringComparison)(-1)));
                    }
                    catch (ArgumentException error)
                    {
                        Mix(error.ParamName?.Length ?? -1);
                    }

                    var csv = " a,, b ," + input;
                    Mix(csv.Split(',', StringSplitOptions.None).Length);
                    Mix(csv.Split(',', StringSplitOptions.RemoveEmptyEntries).Length);
                    Mix(csv.Split(',', StringSplitOptions.TrimEntries)[1].Length);
                    Mix(csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length);
                    Mix(string.Join("|", csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Length);

                    Mix(Apply(Mode.Add, input, 3));
                    Mix(Apply(Mode.Subtract, input, 3));
                    Mix(Apply(Mode.Multiply, input, 3));
                    Mix(Apply(Mode.Negate, input, 3));
                    Mix(Apply((Mode)42, input, 3));
                    Mix(Apply((Mode)(-3), input, 3));
                    try
                    {
                        Mix(Apply(Mode.Divide, input, input - input));
                    }
                    catch (DivideByZeroException)
                    {
                        Mix(77);
                    }
                    Mix(Twice(Mode.Multiply, input));
                    Mix(Twice(Mode.Subtract, input));
                    Mix(Opaque(Mode.Add, null));
                    Mix(Opaque(Mode.Add, "x" + input));
                    Mix(Opaque(Mode.Negate, null));
                    Mix(Opaque(Mode.Negate, "abc" + input));
                    try
                    {
                        Mix(Opaque(Mode.Divide, null));
                    }
                    catch (ArgumentOutOfRangeException error)
                    {
                        Mix(error.ParamName!.Length);
                    }
                    Mix(Normalized(Mode.Add, input));
                    Mix(Normalized(Mode.Multiply, input + 1));

                    Mix(Shape(" ab" + input + " ", Options.None).Length);
                    Mix(Shape(" ab" + input + " ", Options.Trim));
                    Mix(Shape(" ab" + input + " ", Options.Trim | Options.Upper));
                    Mix(Shape(" ab" + input + " ", Options.Trim | Options.Upper | Options.Twice));
                    Mix(Shape(" ab" + input + " ", (Options)8).Length);

                    Mix(Pick(true, input));
                    Mix(Pick(false, input));
                    Mix(Step(Delta.Down, input));
                    Mix(Step(Delta.Up, input));
                    Mix(Step(Delta.Same, input));
                    Mix(Step((Delta)(-100), input));
                    Mix(Scale(Level.High, input));
                    Mix(Scale(Level.Low, input));
                    Mix(Scale((Level)150, input));
                    Mix(Far(Wide.Far, input));
                    Mix(Far(Wide.Near, input));
                    Mix(Walk(Mode.Add, input + 6));
                    Mix(Flip(true, input + 3));
                    Mix(Flip(false, input));

                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 5])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
