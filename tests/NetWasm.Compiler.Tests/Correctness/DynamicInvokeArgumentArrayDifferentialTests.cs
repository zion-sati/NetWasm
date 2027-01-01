// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// What the array that a caller gave Delegate.DynamicInvoke holds after the call, and the boxes that were in it, against desktop .NET.
public sealed class DynamicInvokeArgumentArrayDifferentialTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O1, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.None, "Release-Wasm64-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void TheCallersArrayIsAsOnDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture(
            "DynamicInvokeArgumentArray", "NetWasm.Correctness.DynamicInvokeArgumentArray", Source, [.. Enumerable.Range(0, 19)])
        {
            CaseId = "delegates.dynamic-invoke-argument-array",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            // DynamicInvoke brings in the platform's event loop, as for DelegateCompatibilityTests.
            RequiresReactor = true,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare what DynamicInvoke leaves in the caller's array with desktop .NET.",
            Optimization = optimization,
        });

    // The result is a hash of what the call gave and of each element after it; the trace has a bit for each element that is still the
    // caller's own object, and one for each box of the caller's that changed.
    private const string Source = """
        #nullable disable
        using System;

        namespace NetWasm.Correctness.DynamicInvokeArgumentArray;

        public enum Color { Red, Green }
        public struct Pair { public int A; public string B; public override string ToString() => "P" + A + B; }

        public delegate int ByReference(ref int first, ref Pair second, ref Color third, ref string fourth);
        public delegate int Mixed(int first, ref long second, Pair third, out Pair fourth, string fifth);
        public delegate int One(ref int only);
        public delegate int Texts(ref string first, out object second, string third);

        public static class EntryPoint
        {
            private static int _trace;
            private static string _text = "";

            public static int Run(int input)
            {
                _trace = 0;
                _text = "";
                Func<int, Pair, Color, string, long, double, int> values = ByValue;
                switch (input)
                {
                    case 0: Invoke(values, null, null, null, null, null, null); break;
                    case 1: Invoke(values, (byte)1, new Pair { A = 1 }, 1, "s", (short)2, 3f); break;
                    case 2: Invoke(values, Color.Green, new Pair { A = 1 }, (byte)1, "s", 'a', 3); break;
                    case 3: Invoke((ByReference)Set, null, null, null, null); break;
                    case 4: Invoke((ByReference)Set, 1, new Pair { A = 1, B = "b" }, Color.Red, "s"); break;
                    case 5: Invoke((ByReference)Keep, null, null, null, null); break;
                    case 6: Invoke((ByReference)Keep, 1, new Pair { A = 1 }, Color.Red, "s"); break;
                    case 7: Invoke((Mixed)Mix, null, null, null, null, null); break;
                    case 8: Invoke((Mixed)Mix, (byte)3, 4L, new Pair { A = 5 }, new Pair { A = 6 }, "t"); break;
                    case 9: Invoke((One)Throws, new object[] { null }); break;
                    case 10: Invoke((One)Throws, 1); break;
                    case 11: Invoke((One)Throws, "no number"); break;
                    case 12: Invoke((Func<int, int, int>)((first, second) => first + second), null, "no"); break;
                    case 13: Invoke((Func<int, int>)(static value => value / 0 + value), new object[] { null }); break;
                    case 14: Invoke((Func<string, object, int>)((first, second) => first.Length), "text", null); break;
                    case 15: SharedBox(); break;
                    case 16: Invoke((Texts)Write, "a", "b", "c"); break;
                    case 17: Invoke((Texts)Write, null, null, null); break;
                    default: Invoke((Texts)WriteAndThrow, "a", "b", "c"); break;
                }
                var hash = 17;
                foreach (var letter in _text) hash = hash * 31 + letter;
                return hash;
            }

            public static int Trace() => _trace;

            public static int TraceCount() => _text.Length;

            private static void Invoke(Delegate target, params object[] arguments)
            {
                var before = (object[])arguments.Clone();
                var shown = Array.ConvertAll(arguments, Text);
                try { _text += target switch
                {
                    Func<int, Pair, Color, string, long, double, int> values => values.DynamicInvoke(arguments),
                    ByReference references => references.DynamicInvoke(arguments),
                    Mixed mixed => mixed.DynamicInvoke(arguments),
                    One one => one.DynamicInvoke(arguments),
                    Texts texts => texts.DynamicInvoke(arguments),
                    Func<int, int, int> two => two.DynamicInvoke(arguments),
                    Func<int, int> single => single.DynamicInvoke(arguments),
                    Func<string, object, int> objects => objects.DynamicInvoke(arguments),
                    _ => "?",
                }; }
                catch (Exception exception) { _text += exception is System.Reflection.TargetInvocationException ? "target" : exception is ArgumentException ? "argument" : "other"; }
                for (var index = 0; index < arguments.Length; index++)
                {
                    _text += "," + Text(arguments[index]);
                    if (ReferenceEquals(before[index], arguments[index])) _trace |= 1 << index;
                    if (Text(before[index]) != shown[index]) _trace |= 256 << index;
                }
            }

            // Another array holds the box too, and the call is made twice with the array it changed.
            private static void SharedBox()
            {
                object box = 5;
                object[] first = [box], second = [box];
                One add = static (ref int only) => only += 2;
                add.DynamicInvoke(first);
                add.DynamicInvoke(first);
                _text = Text(first[0]) + Text(second[0]) + Text(box);
            }

            // The program has no names of types.
            private static string Text(object value) => value switch
            {
                null => "null", int => "int ", byte => "byte ", short => "short ", char => "char ", long => "long ", float => "float ",
                double => "double ", Color => "color ", Pair => "pair ", string => "string ", _ => "other ",
            } + value;

            private static int ByValue(int first, Pair second, Color third, string fourth, long fifth, double sixth) =>
                first + second.A * 3 + (int)third * 5 + (fourth?.Length ?? 7) + (int)fifth + (int)sixth;

            private static int Set(ref int first, ref Pair second, ref Color third, ref string fourth)
            {
                (first, third, fourth) = (first + 1, Color.Green, fourth + "x");
                second.A += 2;
                second.B = "c" + first;
                GC.Collect();
                return first;
            }

            private static int Keep(ref int first, ref Pair second, ref Color third, ref string fourth) => 3;

            private static int Mix(int first, ref long second, Pair third, out Pair fourth, string fifth)
            {
                second += first;
                fourth = new Pair { A = third.A + 1, B = fifth };
                (first, third) = (9, default);
                return first;
            }

            private static int Write(ref string first, out object second, string third)
            {
                (first, second) = (first + "x", third + "y");
                GC.Collect();
                return 4;
            }

            private static int WriteAndThrow(ref string first, out object second, string third)
            {
                (first, second) = (first + "x", third + "y");
                throw new InvalidOperationException();
            }

            private static int Throws(ref int only)
            {
                only = 9;
                throw new InvalidOperationException();
            }
        }
        """;
}
