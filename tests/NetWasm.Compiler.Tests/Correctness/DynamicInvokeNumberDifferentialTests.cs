// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Delegate.DynamicInvoke gives a number parameter any number that widens to it, with an enum counting as its underlying type:
// every pair of a value and a parameter type, against desktop .NET.
public sealed class DynamicInvokeNumberDifferentialTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization, string> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, string>();
        foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None, FinalWasmOptimization.O1,
                     FinalWasmOptimization.O3, FinalWasmOptimization.Oz])
        {
            cases.Add(optimization, "Release-Wasm32-Direct-Linked");
        }
        cases.Add(FinalWasmOptimization.None, "Release-Wasm64-Direct-Linked");
        cases.Add(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked");
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EachNumberReachesEachParameterAsOnDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture(
            "DynamicInvokeNumbers", "NetWasm.Correctness.DynamicInvokeNumbers", Source, [.. Enumerable.Range(0, 25)])
        {
            CaseId = "delegates.dynamic-invoke-numbers",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            // DynamicInvoke brings in the platform's event loop, as for DelegateCompatibilityTests.
            RequiresReactor = true,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare which numbers DynamicInvoke accepts, and what they become, with desktop .NET.",
            Optimization = optimization,
        });

    // A row per parameter type: the trace has a bit for each value it takes, and the result is a hash of what they became.
    private const string Source = """
        using System;

        namespace NetWasm.Correctness.DynamicInvokeNumbers;

        public enum SmallSigned : sbyte { Value = -3 }
        public enum Small : byte { Value = 200 }
        public enum ShortSigned : short { Value = -300 }
        public enum Short : ushort { Value = 60000 }
        public enum Plain { Value = -70000 }
        public enum Unsigned : uint { Value = 4000000000 }
        public enum LongSigned : long { Value = -5000000000 }
        public enum Long : ulong { Value = 18000000000000000000 }

        public delegate string Join(double first, Small second, long third, ref int fourth);

        public static class EntryPoint
        {
            private static int _taken;
            private static int _hash;

            private static readonly object[] s_values =
            [
                true, 'x', (sbyte)-3, (byte)200, (short)-300, (ushort)60000, -70000, 4000000000u, -5000000000L, 18000000000000000000UL,
                1.5f, 2.5, (nint)(-7), (nuint)7,
                SmallSigned.Value, Small.Value, ShortSigned.Value, Short.Value, Plain.Value, Unsigned.Value, LongSigned.Value, Long.Value,
                1.25m, new DateTime(5), "text", 16777217, long.MaxValue,
            ];

            public static int Run(int input)
            {
                _taken = 0;
                _hash = 17;
                switch (input)
                {
                    case 0: Row<bool>(); break;
                    case 1: Row<char>(); break;
                    case 2: Row<sbyte>(); break;
                    case 3: Row<byte>(); break;
                    case 4: Row<short>(); break;
                    case 5: Row<ushort>(); break;
                    case 6: Row<int>(); break;
                    case 7: Row<uint>(); break;
                    case 8: Row<long>(); break;
                    case 9: Row<ulong>(); break;
                    case 10: Row<float>(); break;
                    case 11: Row<double>(); break;
                    case 12: Row<nint>(); break;
                    case 13: Row<nuint>(); break;
                    case 14: Row<SmallSigned>(); break;
                    case 15: Row<Small>(); break;
                    case 16: Row<ShortSigned>(); break;
                    case 17: Row<Short>(); break;
                    case 18: Row<Plain>(); break;
                    case 19: Row<Unsigned>(); break;
                    case 20: Row<LongSigned>(); break;
                    case 21: Row<Long>(); break;
                    case 22: Row<decimal>(); break;
                    case 23: Row<DateTime>(); break;
                    default: Together(); break;
                }
                return _hash;
            }

            public static int Trace() => _taken;

            public static int TraceCount() => _hash;

            private static void Row<T>() where T : struct
            {
                Func<T, T> same = static value => value;
                for (var index = 0; index < s_values.Length; index++)
                {
                    object[] arguments = [s_values[index]];
                    try
                    {
                        var result = same.DynamicInvoke(arguments);
                        if (result is not T || !ReferenceEquals(arguments[0], s_values[index])) continue;
                        _taken |= 1 << index;
                        Add(result);
                    }
                    catch (ArgumentException)
                    {
                        _hash = _hash * 31 + 1;
                    }
                }
            }

            // The bits of the result, whatever its type.
            private static void Add(object result)
            {
                var bits = result switch
                {
                    bool value => value ? 1L : 0L,
                    char value => value,
                    float value => BitConverter.SingleToInt32Bits(value),
                    double value => BitConverter.DoubleToInt64Bits(value),
                    nint value => value,
                    nuint value => (long)value,
                    ulong value => (long)value,
                    Long value => (long)value,
                    DateTime value => value.Ticks,
                    decimal value => (long)(value * 100),
                    Enum value => Convert.ToInt64(value),
                    _ => Convert.ToInt64(result),
                };
                _hash = _hash * 31 + (int)bits + (int)(bits >> 32);
            }

            // Several parameters, each with a conversion of its own; one passed by reference takes only its own type.
            private static void Together()
            {
                Join join = static (double first, Small second, long third, ref int fourth) =>
                    (int)(first * 2) + " " + (int)second + " " + third + " " + ++fourth;
                object[] arguments = [Short.Value, (byte)9, 'c', 41];
                if ((string)join.DynamicInvoke(arguments)! == "120000 9 99 42") _taken |= 1;
                if (arguments[0] is Short.Value && arguments[1] is (byte)9 && arguments[2] is 'c' && arguments[3] is 42) _taken |= 2;
                object[][] refused =
                [
                    [1.5, (short)9, 1L, 41], [1.5, Small.Value, 1UL, 41], [1m, Small.Value, 1L, 41],
                    [1.5, Small.Value, 1L, (short)41], [1.5, Small.Value, 1L, Plain.Value],
                ];
                for (var index = 0; index < refused.Length; index++)
                {
                    try { join.DynamicInvoke(refused[index]); }
                    catch (ArgumentException) { _taken |= 4 << index; }
                }
            }
        }
        """;
}
