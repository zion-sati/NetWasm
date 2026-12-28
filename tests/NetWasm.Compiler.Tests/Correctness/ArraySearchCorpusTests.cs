// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// What the searches of an Array for an object ask, against desktop .NET: an element that is no null is asked for its Equals, a
// null finds only a null without asking any. The classes count the calls and answer the opposite of what holds, so where the
// search ends and the count tell who was asked.
public sealed class ArraySearchCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AnswersAndCallsMatchDesktop() => runner.Run(new(
        "ArraySearch", "NetWasm.Correctness.ArraySearch", Source, [.. Enumerable.Range(0, 41)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    private const string Source = """
        using System;
        using System.Collections;

        namespace NetWasm.Correctness.ArraySearch;

        public sealed class Yes
        {
            public override bool Equals(object? other) { EntryPoint.Calls++; return true; }
            public override int GetHashCode() => 1;
        }

        public sealed class No
        {
            public override bool Equals(object? other) { EntryPoint.Calls++; return false; }
            public override int GetHashCode() => 1;
        }

        // Says it equals null.
        public struct YesValue
        {
            public int Number;
            public override bool Equals(object? other) { EntryPoint.Calls++; return other is null || other is YesValue { Number: 7 }; }
            public override int GetHashCode() => 1;
        }

        public struct Plain { public int Number; }

        public enum Small : byte { Zero, One, Two }

        public static class EntryPoint
        {
            public static int Calls;

            private static readonly No s_no = new();

            // As many calls as elements, so that the first search from either end tells itself from the others.
            private static int Both(Array array, object? value) =>
                (Array.IndexOf(array, value) + 5) * 10 + Array.LastIndexOf(array, value) + 5;

            private static Array From(int lowerBound, params int[] values)
            {
                var array = Array.CreateInstance(typeof(int), [values.Length], [lowerBound]);
                for (var index = 0; index < values.Length; index++) array.SetValue(values[index], lowerBound + index);
                return array;
            }

            private static Array Filled(object value)
            {
                var array = Array.CreateInstance(typeof(object), [2], [1]);
                array.SetValue(value, 1);
                return array;
            }

            private static int Answer(int input) => input switch
            {
                0 => Both(new object?[] { new Yes(), null, null, new Yes() }, null),
                1 => Both(new object?[] { new Yes(), new Yes() }, null),
                2 => Both(new object?[] { null, s_no, s_no, null }, s_no),
                3 => Both(new object?[] { null, new Yes(), new Yes(), null }, new object()),
                4 => Both(new Yes?[] { new(), null, new() }, null),
                5 => Both(new string?[] { "a", null, "b", "a" }, "a"),
                6 => Both(new string?[] { "a", "b" }, 1),
                7 => Both(new object[] { double.NaN, 1.0, double.NaN }, double.NaN),
                8 => Both(new[] { 1.0, double.NaN, 2.0 }, double.NaN),
                9 => Both(new[] { 1f, float.NaN, 2f }, float.NaN),
                10 => Both(new[] { 1f, float.NaN }, double.NaN),
                11 => Both(new double?[] { 1, double.NaN, null }, double.NaN),
                12 => Both(new[] { 0.0, -0.0 }, -0.0),
                13 => Both(new[] { 0f, -0f }, -0f),
                14 => Both(new[] { 1, 2, 3, 2 }, 2),
                15 => Both(new[] { 1, 2, 3 }, 2L),
                16 => Both(new[] { 1, 2, 3 }, null),
                17 => Both(new[] { 1u, 2u }, 2),
                18 => Both(new[] { 'a', 'b', 'a' }, 'a'),
                19 => Both(new[] { 'a', 'b' }, (int)'a'),
                20 => Both(new[] { true, false, true }, true),
                21 => Both(new[] { Small.One, Small.Two, Small.One }, Small.One),
                22 => Both(new[] { Small.One, Small.Two }, (byte)1),
                23 => Both(new[] { Small.Zero, Small.Two }, null),
                24 => Both(new int?[] { 1, null, 2, null }, null),
                25 => Both(new int?[] { 1, null, 2 }, 2),
                26 => Both(new YesValue[3], null),
                27 => Both(new YesValue?[] { null, new YesValue(), null }, null),
                28 => Both(new YesValue[3], new YesValue { Number = 7 }),
                29 => Both(new[] { new Plain(), new Plain { Number = 2 } }, new Plain { Number = 2 }),
                30 => Both(new Plain[2], null),
                31 => Both(From(1, 4, 5, 4), 4),
                32 => Both(From(1, 4, 5), 6),
                33 => (((IList)From(1, 4, 5)).Contains(6) ? 1 : 0) + (((IList)From(1, 4, 5)).Contains(4) ? 2 : 0),
                34 => ((IList)new object?[] { new Yes(), null }).IndexOf(null),
                35 => ((IList)new[] { double.NaN }).Contains(double.NaN) ? 1 : 0,
                36 => new ArrayList { new Yes(), null, new Yes() }.IndexOf(null) * 10 +
                    new ArrayList { new Yes(), null, new Yes() }.LastIndexOf(null),
                37 => new ArrayList { null, s_no }.IndexOf(s_no),
                38 => new ArrayList { new Yes() }.Contains(null) ? 1 : 0,
                // No object[], so its elements are asked about null too.
                39 => Both(Array.CreateInstance(typeof(Yes), [2], [1]), null) + Both(Filled(new Yes()), null),
                _ => Array.IndexOf((Array)new object?[] { null, new Yes(), null }, null, 1, 2) * 10 +
                    Array.LastIndexOf((Array)new object?[] { null, new Yes(), null }, null, 1, 2),
            };

            public static int Run(int input)
            {
                Calls = 0;
                var answer = Answer(input);
                return answer * 100 + Calls;
            }

            public static int Trace() => 0;
        }
        """;
}
