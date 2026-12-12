// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct of at most four scalar fields is returned in results and passed by its fields; a callee reads such an
// argument in place from its parameters where it only reads its fields, forwards it whole to a call or returns it, and
// keeps a frame copy otherwise; struct locals, call results and temporaries built for a call stay in lanes. Against
// desktop .NET: arguments through static, instance, virtual, interface, delegate and generic calls and constructors,
// one past the field limit, nested ones, a callee writing its copy and one taking a reference, arguments stored whole
// into locals whose addresses are taken (decimal compares among them), whole array elements passed to calls;
// reference fields of arguments read in place after allocations, so collections meet them; values forwarded and
// returned whole; lanes
// carrying negative short and sbyte fields out of a method with several returns inside a lock, and a value task
// whose source's token passes 32,767 on the way; spans; MemoryStream's asynchronous reads and writes; a GetType()
// guard; a virtual call that only a null receiver can reach; and an exception filter reading a struct argument and a
// call's struct result. A second program, kept apart so neither changes what the other reaches, covers calls the
// compiler expands in place or generates: a tuple Math.DivRem deconstructed into a property of an explicit-layout
// struct reached by reference, as decimal division does; tuples of wide integers, one built through its fields' fields,
// and decimal arithmetic; expression
// trees and DynamicInvoke passing and returning structs; a multicast delegate of a struct with reference fields; and an
// array's interface methods taking structs.
public sealed class StructConventionDifferentialTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization, string> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, string>();
        foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None, FinalWasmOptimization.O1,
                     FinalWasmOptimization.O3, FinalWasmOptimization.Oz])
        {
            cases.Add(optimization, "Release-Wasm32-Direct-Linked");
            cases.Add(optimization, "Debug-Wasm32-Direct-Linked");
        }
        // References and addresses are 64-bit there, so the fields' parameters and lanes are too.
        cases.Add(FinalWasmOptimization.None, "Release-Wasm64-Direct-Linked");
        cases.Add(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked");
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void StructConventionsMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture(
            "StructConventions", "NetWasm.Correctness.StructConventions", Source, [0, 1, 2, 3, 4, 5])
        {
            CaseId = "values.struct-conventions",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare NetWasm's struct argument and result conventions with desktop .NET's values.",
            Optimization = optimization,
        });

    [Theory]
    [MemberData(nameof(Cases))]
    public void GeneratedCallersAndExpandedCallsMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture(
            "StructConventionCallers", "NetWasm.Correctness.StructConventionCallers", CallersSource, [0, 1, 2, 3])
        {
            CaseId = "values.struct-convention-callers",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            // DynamicInvoke and the delegates it reaches bring in the platform's event loop, as for DelegateCompatibilityTests.
            RequiresReactor = true,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare the struct conventions of compiler-generated and compiler-expanded calls with desktop .NET.",
            Optimization = optimization,
        });

    [Theory]
    [MemberData(nameof(Cases))]
    public void CallResultsStoredWholeMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture(
            "StructCallResultStores", "NetWasm.Correctness.StructCallResultStores", StoresSource, [0, 1, 2, 3])
        {
            CaseId = "values.struct-call-result-stores",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare call results stored whole into elements, fields, references and locals with desktop .NET.",
            Optimization = optimization,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using System.Threading.Tasks.Sources;

        namespace NetWasm.Correctness.StructConventions;

        public struct Pair { public string Name; public object Box; public int N; }
        public struct Small { public int A; public object O; public short T; public sbyte B; }
        public struct Wide { public long A; public double B; public byte C; }
        public struct Five { public int A, B, C, D, E; }
        public struct Nested { public Pair P; public int X; }

        public interface IMeasure { int Measure(Pair p, Wide w); }

        public class Measurer : IMeasure
        {
            public virtual int Measure(Pair p, Wide w) => p.Name.Length + p.N + (int)w.A + w.C;
        }

        public sealed class Doubled : Measurer
        {
            public override int Measure(Pair p, Wide w) => base.Measure(p, w) * 2;
        }

        public sealed class ElementHolder { public int Index; }

        public sealed class Holder
        {
            public readonly int Sum;
            public Holder(Pair p, Wide w) { Sum = p.N + (int)w.B; }
        }

        public struct Built
        {
            public Pair First;
            public int Second;
            public Built(Pair first, int second) { First = first; Second = second; }
        }

        public abstract class Never
        {
            public abstract int Get(Pair p);
        }

        // Completes at once, checking its token as a value task's source must; the token starts near short's top.
        public sealed class CountingSource : IValueTaskSource<int>
        {
            private short _token = 32760;
            private int _value;

            public short Next(int value) { _value = value; return ++_token; }
            public ValueTaskSourceStatus GetStatus(short token) =>
                token == _token ? ValueTaskSourceStatus.Succeeded : throw new InvalidOperationException("token " + token);
            public int GetResult(short token) => token == _token ? _value : throw new InvalidOperationException("token " + token);
            public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
                continuation(state);
        }

        public static class EntryPoint
        {
            private static int _trace = 17;
            private static readonly List<object> Kept = new List<object>();
            private static readonly object Gate = new object();
            private static readonly CountingSource Counting = new CountingSource();
            private static readonly Never? NeverMade = Nothing();

            private static void Mark(int value) => _trace = unchecked(_trace * 31 + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Never? Nothing() => null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Make(int i) => new Pair { Name = "n" + i, Box = new int[] { i, i + 1 }, N = i };

            // Each read follows allocations, so the reference fields stay rooted from the parameters.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Use(Pair p, Wide w, Five f, Nested n, KeyValuePair<string, object> kv)
            {
                Kept.Add(new byte[48]);
                var name = p.Name.Length;
                Kept.Add(new byte[48]);
                return name + ((int[])p.Box)[1] - p.N + (int)w.A + (int)w.B + w.C + f.A + f.E + n.P.N + ((int[])n.P.Box)[0] +
                    n.X + kv.Key.Length + ((string)kv.Value).Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Echo(Pair p) => p;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Forward(Pair p) => Echo(p);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Mutate(Wide w)
            {
                w.A += 5;
                w.C++;
                return (int)w.A + w.C;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByRef(ref Wide w)
            {
                w.A += 7;
                return (int)w.A;
            }

            // Each argument stored whole into a local whose address is taken: the local is a frame copy the store
            // fills from the parameters; writing the local leaves the argument, and writing the argument after the
            // store leaves the local. Collections, and a recursive call, run between the store and the reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stored(Pair p, Wide w, decimal d, int depth)
            {
                Kept.Add(new byte[48]);
                var copy = p;
                var wide = w;
                var inner = depth > 0 ? Stored(Make(depth + 40), new Wide { A = depth, B = 0.5, C = 9 }, d * 3, depth - 1) : 0;
                Kept.Add(new byte[48]);
                var total = inner + ByRef(ref wide) + (int)wide.A + (int)w.A + wide.C - w.C;
                total += Touch(ref copy) + copy.Name.Length + ((int[])copy.Box)[1] + copy.N + p.N;
                var e = d;
                total += Comparer<decimal>.Default.Compare(e, d) + Comparer<decimal>.Default.Compare(d, e + 1) * 3 +
                    decimal.Compare(e - 1, d) * 5 + (int)(e * 2);
                return total;
            }

            // Whole array elements passed to calls that take them by their fields: a field read between the load and
            // the call, an interface, a virtual and a delegate call; a call between that writes the element; callees
            // that write the array or their parameter; and one that collects and recurses before reading.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Elements(int input)
            {
                var pairs = new Pair[4];
                var wides = new Wide[4];
                for (var j = 0; j < pairs.Length; j++)
                {
                    pairs[j] = Make(j + input);
                    wides[j] = new Wide { A = j * 7, B = j + 0.25, C = (byte)(j + 1) };
                }
                var holder = new ElementHolder { Index = 1 };
                IMeasure[] measures = { new Measurer(), new Doubled() };
                Func<Pair, Wide, int> measure = (p, w) => p.N * 3 + (int)w.B + w.C;
                var total = TakeElement(pairs[input & 3], holder.Index);
                total += TakeElement(pairs[holder.Index], Overwrite(pairs, holder.Index)) * 7;
                total += measures[input & 1].Measure(pairs[2], wides[input & 3]) * 11;
                total += measure(pairs[3], wides[1]) * 13;
                total += WriteArray(pairs, 0, pairs[0]) * 17;
                total += (WriteParameter(pairs[2]) + pairs[2].N + pairs[2].Name.Length) * 19;
                total += Collect(pairs[holder.Index], wides[2], input % 3) * 23;
                return total + pairs[0].N + pairs[1].N + pairs[1].Name.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TakeElement(Pair p, int k) => p.N * 5 + p.Name.Length + ((int[])p.Box)[0] + k;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Overwrite(Pair[] pairs, int i)
            {
                pairs[i] = Make(100 + i);
                return i;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WriteArray(Pair[] pairs, int i, Pair p)
            {
                pairs[i] = Make(200);
                Kept.Add(new byte[64]);
                return p.N + p.Name.Length + ((int[])p.Box)[1];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WriteParameter(Pair p)
            {
                p.N += 1000;
                p.Name = "w";
                return p.N + p.Name.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Collect(Pair p, Wide w, int depth)
            {
                Kept.Add(new byte[48]);
                GC.Collect();
                var inner = depth > 0 ? Collect(Make(depth + 50), w, depth - 1) : 0;
                Kept.Add(new byte[48]);
                return inner + p.Name.Length + ((int[])p.Box)[1] + p.N + (int)w.A + w.C;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredThenWritten(Pair p)
            {
                var copy = p;
                p.N += 100;
                p.Name = "changed";
                return Touch(ref copy) + copy.N * 3 + copy.Name.Length + p.N + p.Name.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Touch(ref Pair p)
            {
                p.N++;
                return p.N;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Recurse(Pair p, int depth) =>
                depth == 0 ? p.N + p.Name.Length : Recurse(new Pair { Name = p.Name + "x", Box = p.Box, N = p.N + 1 }, depth - 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Identity<T>(T value) => value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Small Lanes(int k)
            {
                lock (Gate)
                {
                    if (k < 0) return default;
                    Small result;
                    result.A = k;
                    result.O = Gate;
                    result.T = (short)k;
                    result.B = (sbyte)k;
                    return result;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool SmallMatches(Small small, int k) => small.T == (short)k && small.B == (sbyte)k && small.A == k;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ValueTask<int> Pending(int value)
            {
                lock (Gate)
                {
                    if (value < 0) return new ValueTask<int>(Task.FromResult(-1));
                    var token = Counting.Next(value);
                    return new ValueTask<int>(Counting, token);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lookup(ReadOnlySpan<int> values, ReadOnlySpan<int> table, int count)
            {
                var sum = 0;
                for (var index = 0; index < count; index++) sum ^= table[values[index] & 7] + index;
                return sum;
            }

            private static async Task<int> Awaiting(int input)
            {
                var total = 0;
                for (var i = 0; i < 12; i++) total += await Pending(i + input);
                var stream = new MemoryStream(new byte[64], writable: true);
                var buffer = new byte[3];
                for (var i = 0; i < 6; i++)
                {
                    await stream.WriteAsync(new byte[] { (byte)(i + input), 2, 3 }.AsMemory(), default);
                }
                stream.Position = 0;
                for (var i = 0; i < 6; i++) total += await stream.ReadAsync(buffer.AsMemory(), default) + buffer[0];
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(Pair p, int input)
            {
                try
                {
                    if (input >= 0) throw new InvalidOperationException("x" + input);
                    return 0;
                }
                catch (InvalidOperationException e) when (Make(input + 3) is var made && made.Name.Length + made.N + p.N +
                    e.Message.Length > 2)
                {
                    return 7 + p.N + p.Name.Length;
                }
            }

            public static int Trace() => _trace;

            public static int Run(int input)
            {
                _trace = 17;
                Kept.Clear();
                IMeasure[] measures = { new Measurer(), new Doubled() };
                Func<Pair, Wide, int> measure = (p, w) => p.N * 3 + (int)w.B;
                for (var i = 0; i < 4 + input; i++)
                {
                    var p = Make(i + input);
                    var w = new Wide { A = i, B = i * 1.5, C = (byte)(i + 200) };
                    var f = new Five { A = i, B = 2, C = 3, D = 4, E = i * 2 };
                    var n = new Nested { P = Make(i + 1), X = input };
                    Mark(Use(p, w, f, n, new KeyValuePair<string, object>("k" + i, "v" + input)));
                    Mark(Forward(p).N + Echo(p).Name.Length);
                    Mark(Mutate(w) + (int)w.A + w.C);
                    Mark(ByRef(ref w) + (int)w.A);
                    Mark(Recurse(p, input % 3));
                    Mark(Stored(p, w, (i - 2) * 1.25m + input, input % 3));
                    Mark(StoredThenWritten(p));
                    Mark(Identity(p).N + Identity(w).C);
                    Mark(measures[i & 1].Measure(p, w) + measure(p, w));
                    Mark(new Holder(p, w).Sum + new Built(p, i).First.N);
                    var k = (input + 1) * 20000 + i * 3001;
                    var small = Lanes(k);
                    Mark(SmallMatches(small, k) ? 1 : 0);
                    Mark(small.T + small.B);
                }
                var values = new int[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
                var table = new int[] { 10, 20, 30, 40, 50, 60, 70, 80 };
                Mark(Lookup(values, table, values.Length - input % 3));
                var task = Awaiting(input);
                Mark(task.IsCompleted ? task.Result : -7);
                try { Mark(NeverMade!.Get(Make(input))); }
                catch (NullReferenceException) { Mark(99); }
                Mark(typeof(MemoryStream) == new MemoryStream().GetType() ? 3 : 4);
                Mark(Filtered(Make(input), input));
                Mark(Elements(input));
                return unchecked(_trace * 31 + Kept.Count);
            }
        }
        """;

    private const string CallersSource = """
        using System;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.Linq.Expressions;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.StructConventionCallers;

        public struct Pair { public string Name; public object Box; public int N; }

        [StructLayout(LayoutKind.Explicit)]
        public struct Buf12
        {
            [FieldOffset(0)] public uint U0;
            [FieldOffset(4)] public uint U1;
            [FieldOffset(8)] public uint U2;
            [FieldOffset(0)] private ulong _low64;
            [FieldOffset(4)] private ulong _high64;
            public ulong Low64 { get => _low64; set => _low64 = value; }
            public ulong High64 { get => _high64; set => _high64 = value; }
        }

        public static class EntryPoint
        {
            private static int _trace = 17;

            private static void Mark(int value) => _trace = unchecked(_trace * 31 + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Make(int i) => new Pair { Name = "n" + i, Box = new int[] { i, i + 1 }, N = i };

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static uint Div96By32(ref Buf12 bufNum, uint den)
            {
                ulong tmp, div, rem;
                if (bufNum.U2 != 0)
                {
                    tmp = bufNum.High64;
                    (div, rem) = Math.DivRem(tmp, den);
                    bufNum.High64 = div;
                    tmp = (rem << 32) | bufNum.U0;
                    if (tmp == 0) return 0;
                    (div, rem) = Math.DivRem(tmp, den);
                    bufNum.U0 = (uint)div;
                    return (uint)rem;
                }
                tmp = bufNum.Low64;
                if (tmp == 0) return 0;
                (bufNum.Low64, rem) = Math.DivRem(tmp, den);
                return (uint)rem;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Divide(ulong low, uint high, uint den)
            {
                Unsafe.SkipInit(out Buf12 buf);
                buf.Low64 = low;
                buf.U2 = high;
                var remainder = Div96By32(ref buf, den);
                return unchecked((int)(buf.U2 * 7 + buf.U1 * 5 + buf.U0 * 3 + remainder));
            }

            public static Pair Grow(Pair p, decimal by) => new Pair { Name = p.Name + "+", Box = p.Box, N = p.N + (int)by };

            private static int Generated(int input)
            {
                var hash = Divide(50UL + (ulong)input, 0, 3);
                hash = unchecked(hash * 31 + Divide(0x1_0000_0007UL + (ulong)input, 3, 7));
                var (quotient, remainder) = UInt128.DivRem(((UInt128)ulong.MaxValue << 3) + (uint)input, 1000);
                hash = unchecked(hash * 31 + (int)(ulong)quotient + (int)(ulong)remainder);
                // A divisor above the dividend: DivRem returns (Zero, left), built through the tuple's struct fields.
                var below = new UInt128(0, 0x8000_0000_0000_0000UL + (ulong)input) % new UInt128(1, (ulong)input);
                hash = unchecked(hash * 31 + (int)(ulong)below + (int)((ulong)below >> 40));
                var third = (decimal)(input + 5) / 3m;
                hash = unchecked(hash * 31 + (int)(third * 1000m) + decimal.ToInt32(decimal.Truncate(third * 7)));
                Expression<Func<Pair, decimal, Pair>> growTree = (p, by) => Grow(p, by);
                var grown = growTree.Compile()(Make(input), 2.5m);
                hash = unchecked(hash * 31 + grown.N + grown.Name.Length);
                Func<Pair, decimal, Pair> growing = Grow;
                var invoked = (Pair)growing.DynamicInvoke(Make(input + 1), 1.5m)!;
                hash = unchecked(hash * 31 + invoked.N + invoked.Name.Length);
                Action<Pair> each = p => Mark(p.N);
                each += p => Mark(p.Name.Length + ((int[])p.Box)[1]);
                each(Make(input + 2));
                IList<decimal> list = new decimal[] { 1m, 2m, 3m + input };
                list[1] = 9.5m;
                hash = unchecked(hash * 31 + list.IndexOf(9.5m) + (int)list[2] + (list.Contains(1m) ? 1 : 0));
                var collection = new ObservableCollection<decimal> { 1m };
                collection.Insert(0, 2.5m + input);
                hash = unchecked(hash * 31 + (int)(collection[0] * 10) + collection.Count);
                return hash;
            }

            public static int Trace() => _trace;

            public static int Run(int input)
            {
                _trace = 17;
                Mark(Generated(input));
                return _trace;
            }
        }
        """;

    // Call results the next instruction stores whole, which NetWasm writes from the call's results field by field: into
    // array elements, through references (a ref local, an out parameter), into fields of objects and of a struct
    // through its this, and into locals kept in the frame (their addresses taken). The callees allocate the results'
    // reference fields among other allocations, so collections run before and after each store. The array, object or
    // reference is null, or the index out of range, only after the callee has run and marked the trace; a callee that
    // throws leaves the destination as it was. The calls are direct, virtual, through an interface and through
    // delegates; the values have reference fields, small signed fields, a Vector3 and a generic field. A store into a
    // static field, which keeps its copy, sits among them.
    private const string StoresSource = """
        using System;
        using System.Collections.Generic;
        using System.Numerics;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.StructCallResultStores;

        public struct Pair { public string Name; public object Box; public int N; }
        public struct Small { public short S; public sbyte B; public long L; }
        public struct Placed { public Vector3 V; public int N; }
        public struct Generic<T> { public T Value; public int N; }

        public interface IMaker { Pair Make(int i); }

        public class Maker : IMaker
        {
            public virtual Pair Make(int i) => EntryPoint.Make(i + 100);
        }

        public sealed class Doubled : Maker
        {
            public override Pair Make(int i) => EntryPoint.Make(i * 2);
        }

        public sealed class Holder
        {
            public Pair P;
            public Small S;
            public Placed V;
            public Generic<string> G;
            public int Tail;
        }

        public struct Outer
        {
            public Pair P;
            public int X;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Fill(int i) { P = EntryPoint.Make(i); X = i; }
        }

        public static class EntryPoint
        {
            private static int _trace = 17;
            private static readonly List<object> Kept = new List<object>();
            private static Pair s_pair;

            private static void Mark(int value) => _trace = unchecked(_trace * 31 + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Pair Make(int i)
            {
                Kept.Add(new byte[64]);
                var name = "n" + i;
                Kept.Add(new byte[64]);
                return new Pair { Name = name, Box = new int[] { i, i + 1 }, N = i };
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Marked(int i)
            {
                Mark(1000 + i);
                return Make(i);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Throws(int i)
            {
                Mark(2000 + i);
                throw new InvalidOperationException("t" + i);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Small MakeSmall(int i) => new Small { S = (short)(-30000 - i), B = (sbyte)(-100 - i), L = -i * 1000000007L };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Placed MakePlaced(int i) => new Placed { V = new Vector3(i, -i * 0.5f, i + 0.25f), N = -i };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Vector3 MakeVector(int i) => new Vector3(i * 2f, i + 0.5f, -i);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Generic<T> MakeGeneric<T>(T value, int n) => new Generic<T> { Value = value, N = n };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Out(int i, out Pair p) => p = Make(i + 7);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Touch(ref Pair p)
            {
                p.N += 3;
                return p.Name.Length;
            }

            private static int Hash(Pair p)
            {
                Kept.Add(new byte[32]);
                return p.Name.Length * 7 + ((int[])p.Box)[1] * 3 + p.N;
            }

            private static int Elements(int input)
            {
                var pairs = new Pair[4];
                var smalls = new Small[3];
                var placed = new Placed[2];
                var vectors = new Vector3[3];
                var generics = new Generic<string>[2];
                IMaker[] makers = { new Maker(), new Doubled() };
                Func<int, Pair> making = Make;
                var total = 0;
                for (var i = 0; i < pairs.Length; i++)
                {
                    pairs[i] = Make(i + input);
                    total += Hash(pairs[i]);
                    pairs[i] = makers[i & 1].Make(i);
                    total += Hash(pairs[i]);
                    pairs[(i + 1) & 3] = making(i * 5 + input);
                    total += Hash(pairs[(i + 1) & 3]);
                }
                for (var i = 0; i < smalls.Length; i++)
                {
                    smalls[i] = MakeSmall(i + input);
                    total += smalls[i].S + smalls[i].B + (int)(smalls[i].L >> 7);
                }
                placed[1] = MakePlaced(input);
                vectors[2] = MakeVector(input);
                vectors[0] = MakeVector(input + 1);
                total += (int)(placed[1].V.X * 4 + placed[1].V.Y * 8 + placed[1].V.Z * 16) + placed[1].N;
                total += (int)(vectors[2].X + vectors[2].Y * 2 + vectors[0].Z * 3) + (int)vectors[1].Length();
                generics[1] = MakeGeneric("g" + input, input);
                total += generics[1].Value.Length + generics[1].N + (generics[0].Value is null ? 5 : 0);
                // The callee runs and marks before the store finds the index out of range or the array null.
                try { pairs[4 + input] = Marked(input); }
                catch (IndexOutOfRangeException) { Mark(3); }
                Pair[]? none = input > 10 ? pairs : null;
                try { none![0] = Marked(input + 1); }
                catch (NullReferenceException) { Mark(4); }
                // A callee that throws leaves the element as it was.
                try { pairs[0] = Throws(input); }
                catch (InvalidOperationException e) { Mark(e.Message.Length); }
                return total + Hash(pairs[0]) + Hash(pairs[3]);
            }

            private static int References(int input)
            {
                var pairs = new Pair[3];
                ref var slot = ref pairs[input % 3];
                slot = Make(input + 3);
                Kept.Add(new byte[48]);
                var total = Hash(pairs[input % 3]);
                Out(input, out pairs[(input + 1) % 3]);
                total += Hash(pairs[(input + 1) % 3]);
                Out(input + 1, out var local);
                total += Hash(local);
                try
                {
                    ref var nothing = ref Unsafe.NullRef<Pair>();
                    nothing = Marked(input + 2);
                }
                catch (NullReferenceException) { Mark(5); }
                return total;
            }

            private static int Fields(int input)
            {
                var holder = new Holder { Tail = 77 };
                holder.P = Make(input + 11);
                holder.S = MakeSmall(input + 2);
                holder.V = MakePlaced(input + 3);
                holder.G = MakeGeneric("h" + input, -input);
                Kept.Add(new byte[48]);
                var total = Hash(holder.P) + holder.S.S + holder.S.B + (int)holder.S.L + (int)(holder.V.V.Y * 2) +
                    holder.V.N + holder.G.Value.Length + holder.G.N + holder.Tail;
                var outer = new Outer();
                outer.Fill(input + 4);
                total += Hash(outer.P) + outer.X;
                Holder? missing = input > 10 ? holder : null;
                try { missing!.P = Marked(input + 3); }
                catch (NullReferenceException) { Mark(6); }
                try { holder.P = Throws(input + 1); }
                catch (InvalidOperationException) { Mark(7); }
                s_pair = Make(input + 9);
                return total + Hash(holder.P) + Hash(s_pair);
            }

            private static int Locals(int input)
            {
                var total = 0;
                Pair kept = default;
                for (var i = 0; i < 3; i++)
                {
                    var p = Make(i + input);
                    total += Touch(ref p) + Hash(p);
                    kept = Make(i * 3);
                    Kept.Add(new byte[48]);
                }
                total += Touch(ref kept) + Hash(kept);
                Small small;
                small = MakeSmall(input + 5);
                total += small.S + small.B + (int)(small.L >> 3);
                var placed = MakePlaced(input);
                ref var at = ref placed;
                at.N += 9;
                total += (int)placed.V.Z + placed.N;
                Pair before = Make(50);
                try { before = Throws(input + 2); }
                catch (InvalidOperationException) { Mark(8); }
                return total + Hash(before);
            }

            public static int Trace() => _trace;

            public static int Run(int input)
            {
                _trace = 17;
                Kept.Clear();
                Mark(Elements(input));
                Mark(References(input));
                Mark(Fields(input));
                Mark(Locals(input));
                return _trace;
            }
        }
        """;
}
