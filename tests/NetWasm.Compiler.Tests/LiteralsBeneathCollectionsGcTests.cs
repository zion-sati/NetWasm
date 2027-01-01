// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests;

// A string literal waiting on the evaluation stack while a call collects is in no root frame, since the collector neither
// frees nor moves it. The objects waiting beside it still are: each must read back as built after collections that free
// and reuse memory, also where a literal and an object take turns in one stack slot.
public sealed class LiteralsBeneathCollectionsGcTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace LiteralsBeneathCollectionsFixture;

        public sealed class Holder
        {
            public int Value;

            public Holder(int value) => Value = value;
        }

        public sealed class Named
        {
            public string Name;
            public Holder Held;

            public Named(string name, Holder held)
            {
                Name = name;
                Held = held;
            }
        }

        public static class EntryPoint
        {
            private static Holder? s_sink;
            private static string? s_text;

            // Collects, then reuses what that freed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Collect(int value)
            {
                GC.Collect();
                for (var index = 0; index < 64; index++) s_sink = new Holder(-1 - index);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Holder Make(int value) => new Holder(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Text(int value) => value.ToString();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Same(string first, Holder held, string second, int value) =>
                first == "first" && held.Value == value && second == "second";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Is(string text, string expected, int value) => text == expected && value >= 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Pair(string text, string copy, int value) =>
                (object)text == (object)copy && text == "twice" && value >= 0;

            // Only literals wait here.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool OnlyLiterals(int value) => Is("alone", "alone", Collect(value));

            // An object waits between two literals.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Between(int value) => Same("first", Make(value), "second", Collect(value));

            // The slot holds a literal on one path and an object on the other.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool EitherWay(int value) =>
                Is((value & 1) == 0 ? "even" : Text(value), (value & 1) == 0 ? "even" : Text(value), Collect(value));

            // A literal, then an object, in one slot of one method.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool InTurn(int value) =>
                Is("alone", "alone", Collect(value)) && Is(Text(value), Text(value), Collect(value)) &&
                Is("alone", "alone", Collect(value));

            // The same literal twice is one object, before and after a collection.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Twice(int value) => Pair("twice", "twice", Collect(value));

            // A literal waiting where the call throws, and used again after the catch.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AcrossAThrow(int value)
            {
                try
                {
                    return Is("lost", "lost", Fail(value));
                }
                catch (InvalidOperationException error)
                {
                    return Is(error.Message, "failed", Collect(value));
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Fail(int value)
            {
                Collect(value);
                throw new InvalidOperationException("failed");
            }

            // Literals kept in a field, an array and a static field, beside objects, across collections.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Stored(int value)
            {
                var named = new Named("field", Make(value));
                var items = new object[] { "element", Make(value + 1), "element", Text(value) };
                s_text = "static";
                Collect(value);
                Collect(value);
                return named.Name == "field" && named.Held.Value == value && (object)items[0] == items[2] &&
                    (string)items[0] == "element" && ((Holder)items[1]).Value == value + 1 &&
                    (string)items[3] == Text(value) && s_text == "static";
            }

            // The literal is stored only after the call that collects.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool StoredAfter(int value)
            {
                var items = new string[2];
                items[Collect(value) - value] = "late";
                items[1] = Text(value);
                var named = new Named("built", Make(Collect(value)));
                Collect(value);
                return items[0] == "late" && items[1] == Text(value) && named.Name == "built" && named.Held.Value == value;
            }

            public static int Run(int input)
            {
                for (var value = 0; value < 64; value++)
                {
                    if (!OnlyLiterals(value)) return 10;
                    if (!Between(value)) return 11;
                    if (!EitherWay(value)) return 12;
                    if (!InTurn(value)) return 13;
                    if (!Twice(value)) return 14;
                    if (!AcrossAThrow(value)) return 15;
                    if (!Stored(value)) return 16;
                    if (!StoredAfter(value)) return 17;
                }
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked", FinalWasmOptimization.None)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O3)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    [InlineData("Release-Wasm64-Direct-Linked", FinalWasmOptimization.Oz)]
    public void ObjectsBesideLiteralsReadBackAsBuilt(string cell, FinalWasmOptimization optimization)
    {
        var fixture = new CorpusFixture("LiteralsBeneathCollectionsFixture", "LiteralsBeneathCollectionsFixture", Source, [41])
        {
            CaseId = "frame.literals-beneath-collections",
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            ExposesLegacyTrace = false,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare objects waiting on the evaluation stack beside string literals, across collections, against the desktop runtime.",
            Optimization = optimization,
        };
        runner.Run(fixture);
    }
}
