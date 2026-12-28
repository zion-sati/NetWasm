// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Who answers a comparison with null and of an object with itself, against desktop .NET: object.Equals and the comparers
// answer without asking the object, and ValueType.Equals asks a field's own Equals about both. The classes count the calls
// and answer the opposite of what holds, so the answer and the count tell who gave it.
public sealed class ObjectEqualsCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AnswersAndCallsMatchDesktop() => runner.Run(new(
        "ObjectEquals", "NetWasm.Correctness.ObjectEquals", Source, [.. Enumerable.Range(0, 21)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    private const string Source = """
        using System;
        using System.Collections;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.ObjectEquals;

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

        public struct YesValue
        {
            public override bool Equals(object? other) { EntryPoint.Calls++; return true; }
            public override int GetHashCode() => 1;
        }

        public struct Holder
        {
            public object? Field;
            public int Number;
        }

        public static class EntryPoint
        {
            public static int Calls;

            private static Holder Hold(object? value) => new() { Field = value, Number = 1 };

            private static bool Answer(int input)
            {
                var no = new No();
                object boxed = new YesValue();
                return input switch
                {
                    0 => object.Equals(new Yes(), null),
                    1 => object.Equals(null, new Yes()),
                    2 => object.Equals(null, null),
                    3 => object.Equals(no, no),
                    4 => object.Equals(new Yes(), new object()),
                    5 => object.Equals(no, new object()),
                    6 => object.Equals(boxed, null),
                    7 => object.Equals(double.NaN, double.NaN),
                    8 => Hold(new Yes()).Equals(Hold(null)),
                    9 => Hold(null).Equals(Hold(new Yes())),
                    10 => Hold(null).Equals(Hold(null)),
                    11 => Hold(no).Equals(Hold(no)),
                    12 => EqualityComparer<Yes>.Default.Equals(new Yes(), null),
                    13 => EqualityComparer<No>.Default.Equals(no, no),
                    14 => ((IEqualityComparer)EqualityComparer<Yes>.Default).Equals(new Yes(), null),
                    15 => ((IEqualityComparer)EqualityComparer<No>.Default).Equals(no, no),
                    16 => Nullable.Equals<YesValue>(new YesValue(), null),
                    17 => ((YesValue?)new YesValue()).Equals(null),
                    18 => Tuple.Create(new Yes()).Equals(Tuple.Create<Yes?>(null)),
                    19 => (new Yes(), 1).Equals((null!, 1)),
                    _ => ((IStructuralEquatable)new object[] { new Yes() }).Equals(new object?[] { null }, EqualityComparer<object>.Default),
                };
            }

            public static int Run(int input)
            {
                Calls = 0;
                var answer = Answer(input);
                return (answer ? 10 : 0) + Calls;
            }

            public static int Trace() => 0;
        }
        """;
}
