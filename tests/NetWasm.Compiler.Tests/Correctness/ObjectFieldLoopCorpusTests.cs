// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that fill an object the method made, as `list.Add(x)` does, against desktop .NET. The loop reads the object's fields
// from locals when no one else has the object, so each case is a way a field could change behind the loop's back, or a way
// something could see the object before a store has reached it: a method that grows it, throws or is run through another
// reference to it, a selector that reads the object it fills, an enumerator that must notice a change, an async method that has
// the object while it waits and goes on in the middle of the loop.
public sealed class ObjectFieldLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsThatFillAnObjectMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ObjectFieldLoops" + optimization, "NetWasm.Correctness.ObjectFieldLoops", Source, [.. Enumerable.Range(0, 33)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // A loop with the object's fields in locals stores them and loads none: the loads after the call that makes room are behind it
    // with the call. The call stays, and the loads with it, where the loop is in a protected block, an iteration does more than its
    // step after the call, or two objects are filled. In the others someone else has the object. At Oz no loop does it, since that is
    // more code.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OnlyAnObjectNoOneElseHasHasItsFieldsInLocals(FinalWasmOptimization optimization)
    {
        string[] fitting = ["Fill", "FillEach", "FillGuarded", "FillObjects", "FillOpened", "FillOwn", "FillSized"];
        string[] staying = ["FillAndLeave", "FillAndThrow", "FillKinds", "FillPassed", "FillTwo", "FillUntilFull"];
        string[] others =
        [
            "FillAliased", "FillBased", "FillCaptured", "FillCutByAnother", "FillCutLater", "FillFluent", "FillForgotten", "FillHanded",
            "FillListCut", "FillRegistered", "FillThroughReference", "FillValued",
        ];
        string[] held = optimization == FinalWasmOptimization.Oz ? [] : fitting;
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(new CompilerOptions(assets.CompileOptimizedSource("ObjectFieldLoops" + optimization, Source),
            [.. assets.Framework], "NetWasm.Correctness.ObjectFieldLoops.EntryPoint", "Run", [], Optimization: optimization));

        var bodies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.DeclaringType.FullName == "NetWasm.Correctness.ObjectFieldLoops.EntryPoint").ToArray();
        string[] all = [.. fitting, .. staying, .. others];
        var missing = all.Except(bodies.Select(static body => body.Method.Definition.Name)).ToArray();
        Assert.True(missing.Length == 0, "not in the program: " + string.Join(", ", missing));
        var actual = string.Join(", ", bodies.Where(static body => StoresWithoutLoading(body.Body.Instructions))
            .Select(static body => body.Method.Definition.Name).Intersect(all).Order(StringComparer.Ordinal));
        Assert.True(string.Join(", ", held) == actual, "fields in locals: " + actual);
    }

    private static bool StoresWithoutLoading(ImmutableArray<CilInstruction> code)
    {
        var indices = Enumerable.Range(0, code.Length).ToDictionary(index => code[index].Offset);
        var loops = Enumerable.Range(0, code.Length)
            .Where(end => code[end].Operand is CilOperand.BranchTarget { Offset: var target } && target < code[end].Offset)
            .Select(end => (Start: indices[((CilOperand.BranchTarget)code[end].Operand).Offset], End: end)).ToArray();
        return loops.Where(loop => !loops.Any(inner => inner != loop && inner.Start >= loop.Start && inner.End <= loop.End))
            .Select(loop => code[loop.Start..loop.End].Select(static instruction => instruction.Operation).ToHashSet())
            .Any(static held => held.Contains(CilOperation.StoreField) && !held.Contains(CilOperation.LoadField));
    }

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.ObjectFieldLoops;

        public interface ICounted { int Total { get; set; } }

        // What awaits it goes on inside Open, on every platform.
        public sealed class Gate : INotifyCompletion
        {
            private Action _waiting;
            public bool IsCompleted => false;
            public Gate GetAwaiter() => this;
            public void GetResult() { }
            public void OnCompleted(Action continuation) => _waiting += continuation;

            public void Open()
            {
                var waiting = _waiting;
                _waiting = null;
                waiting?.Invoke();
            }
        }

        // Add is inlined, the method that grows the list is not. It throws past the limit, once it has changed the version.
        public class Bag<T> : ICounted
        {
            public T[] Items = [];
            public int Count;
            public int Version;
            public int Limit = int.MaxValue;

            public int Total { get => Count; set => Count = value; }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(T item)
            {
                Version++;
                var items = Items;
                var count = Count;
                if ((uint)count < (uint)items.Length)
                {
                    Count = count + 1;
                    items[count] = item;
                }
                else
                {
                    Grow(item);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Grow(T item)
            {
                Version += 100;
                if (Count >= Limit) throw new InvalidOperationException("full");
                Array.Resize(ref Items, Count == 0 ? 2 : Count * 2);
                Items[Count++] = item;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Bag<T> With(T item) { Add(item); return this; }

            public async Task CutLater(Gate gate)
            {
                await gate;
                Count = 0;
            }
        }

        public sealed class Registered : Bag<int>
        {
            public static Registered Last;
            public int Own;
            public Registered() => Last = this;
        }

        public abstract class Announced
        {
            public static Announced Last;
            protected Announced() => Last = this;
            public abstract void Bump();
        }

        public sealed class Based : Announced
        {
            public int Count;
            public int Seen;
            [MethodImpl(MethodImplOptions.NoInlining)] public override void Bump() => Count += 10;
        }

        public struct Pair { public int Left; public long Right; }

        public sealed class Kinds
        {
            public byte Small;
            public short Short;
            public long Long;
            public double Double;
            public float Single;
            public Pair Pair;
            public string Text = "";
            public int Calls;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Change(int value)
            {
                Calls++;
                Small ^= (byte)value;
                Short = (short)(Short * 3 + value);
                Long -= value;
                Double /= 2;
                Single += 0.25f;
                Pair.Left = value;
                Pair.Right++;
                Text = Text.Length > 5 ? "" : Text + (char)('a' + (value & 7));
            }
        }

        public static class EntryPoint
        {
            private static List<int> s_list;
            private static Gate s_gate;
            private static int s_calls;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var size in (int[])[0, 1, 3, 4, 5, 17, 40])
                {
                    var values = new int[size];
                    for (var index = 0; index < size; index++) values[index] = (index * 7 + input) % 23;
                    hash = Mix(hash, Case(input, values));
                }
                return hash;
            }

            private static int Case(int input, int[] values)
            {
                try
                {
                    return input switch
                    {
                        0 => Of(Fill(values)),
                        1 => Of(FillEach(values)),
                        2 => OfText(FillObjects(values)),
                        3 => Of(FillSized(values, 6)),
                        4 => Of(FillOwn(values)),
                        5 => Of(FillGuarded(values)),
                        6 => Of(FillUntilFull(values)),
                        7 => FillKinds(values),
                        8 => Of(FillPassed(values)),
                        9 => Of(FillAliased(values)),
                        10 => Of(FillCaptured(values)),
                        11 => Of(FillHanded(values)),
                        12 => FillRegistered(values),
                        13 => FillBased(values),
                        14 => Of(FillFluent(values)),
                        15 => Of(FillThroughReference(values)),
                        16 => FillWhileItIsRead(values),
                        17 => FillGroups(values),
                        18 => FillAndThrow(values),
                        19 => FillAndCatchEach(values),
                        20 => FillOthers(values),
                        21 => FillTwo(values),
                        22 => FillAndLeave(values),
                        23 => FillAtomically(values),
                        24 => SumOfAnotherOne(values),
                        25 => SumUntilItIsGone(values),
                        26 => SumThroughReference(values),
                        27 => Of(FillOpened(values)),
                        28 => Of(FillCutLater(values)),
                        29 => Of(FillCutByAnother(values)),
                        30 => Of(FillForgotten(values)),
                        31 => FillValued(values),
                        32 => Of(FillListCut(values)),
                        _ => 0,
                    };
                }
                catch (InvalidOperationException) { return -1; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> Fill(int[] values)
            {
                var list = new List<int>();
                foreach (var value in values) if (value > 4) list.Add(value);
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> FillEach(int[] values)
            {
                var list = new List<int>();
                foreach (var value in values) list.Add(value * 3);
                return list;
            }

            // Every string is new, and only the list's array has it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<string> FillObjects(int[] values)
            {
                var list = new List<string>();
                foreach (var value in values) if (value != 7) list.Add(value.ToString() + "!");
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> FillSized(int[] values, int size)
            {
                var list = new List<int>(size);
                foreach (var value in values) if ((value & 1) != 0) list.Add(value);
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillOwn(int[] values)
            {
                var bag = new Bag<int>();
                foreach (var value in values) if (value > 4) bag.Add(value);
                return bag;
            }

            // The condition and the value read the list the loop fills.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> FillGuarded(int[] values)
            {
                var list = new List<int>();
                foreach (var value in values) if (list.Count < 12) list.Add(value + list.Count * 100);
                return list;
            }

            // What the list holds, its count and its version when the method that grows it has thrown.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillUntilFull(int[] values)
            {
                var bag = new Bag<int>();
                bag.Limit = 8;
                try
                {
                    foreach (var value in values) bag.Add(value);
                }
                catch (InvalidOperationException) { bag.Version += 1000; }
                return bag;
            }

            // Fields of every width, changed in the loop and by a method on an arm.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillKinds(int[] values)
            {
                var kinds = new Kinds();
                var hash = 0;
                foreach (var value in values)
                {
                    kinds.Small += 100;
                    kinds.Short += 20_000;
                    kinds.Long += value * 1_000_000_007L;
                    kinds.Double += value / 3.0;
                    if (value > 15) kinds.Change(value);
                    hash = Mix(hash, kinds.Small + kinds.Short + (int)kinds.Long + (int)(kinds.Double * 100) + (int)(kinds.Single * 4));
                    hash = Mix(hash, kinds.Pair.Left + (int)kinds.Pair.Right + kinds.Text.Length);
                }
                return Mix(hash, kinds.Calls);
            }

            // Passed as an interface to a method that changes it and is then done with it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillPassed(int[] values)
            {
                var bag = new Bag<int>();
                foreach (var value in values)
                {
                    bag.Add(value);
                    if (value == 7) Cut(bag);
                }
                return bag;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Cut(Bag<int> bag) { bag.Count /= 2; bag.Items = [.. bag.Items, 1, 2, 3]; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillAliased(int[] values)
            {
                var bag = new Bag<int>();
                var other = bag;
                foreach (var value in values)
                {
                    bag.Add(value);
                    if (value > 10) other.Add(-value);
                }
                return bag;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> FillCaptured(int[] values)
            {
                var list = new List<int>();
                Action<int> add = value => list.Add(-value);
                foreach (var value in values)
                {
                    list.Add(value);
                    if (value > 10) add(value);
                }
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> FillHanded(int[] values)
            {
                var list = new List<int>();
                s_list = list;
                foreach (var value in values)
                {
                    list.Add(value);
                    if (value > 10) AddElsewhere(value);
                }
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static void AddElsewhere(int value) => s_list.Add(-value);

            // The fourth call lets go on what waits at the gate, without having the object the loop fills.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Open(int value)
            {
                if (++s_calls == 4) s_gate.Open();
                return value;
            }

            private static Gate NewGate()
            {
                s_calls = 0;
                return s_gate = new Gate();
            }

            // No one waits.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillOpened(int[] values)
            {
                NewGate();
                var bag = new Bag<int>();
                foreach (var value in values) bag.Add(Open(value));
                return bag;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillCutLater(int[] values)
            {
                var gate = NewGate();
                var bag = new Bag<int>();
                _ = bag.CutLater(gate);
                foreach (var value in values) bag.Add(Open(value));
                return bag;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillCutByAnother(int[] values)
            {
                var gate = NewGate();
                var bag = new Bag<int>();
                _ = Cut(bag, gate);
                foreach (var value in values) bag.Add(Open(value));
                return bag;
            }

            private static async Task Cut(Bag<int> bag, Gate gate)
            {
                await gate;
                (bag.Count, bag.Items) = (1, new int[2]);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillForgotten(int[] values)
            {
                var gate = NewGate();
                var bag = new Bag<int>();
                Forget(bag, gate);
                foreach (var value in values) bag.Add(Open(value));
                return bag;
            }

            private static async void Forget(Bag<int> bag, Gate gate)
            {
                await gate;
                bag.Add(-1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillValued(int[] values)
            {
                var gate = NewGate();
                var bag = new Bag<int>();
                var counted = Counted(bag, gate);
                foreach (var value in values) bag.Add(Open(value));
                return Mix(Of(bag), counted.IsCompleted ? counted.Result : -1);
            }

            private static async ValueTask<int> Counted(Bag<int> bag, Gate gate)
            {
                await gate;
                var count = bag.Count;
                bag.Count = 0;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> FillListCut(int[] values)
            {
                var gate = NewGate();
                var list = new List<int>();
                _ = Clear(list, gate);
                foreach (var value in values) list.Add(Open(value));
                return list;
            }

            private static async Task Clear(List<int> list, Gate gate)
            {
                await gate;
                list.Clear();
                list.Capacity = 2;
            }

            // The constructor hands the object on.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillRegistered(int[] values)
            {
                var registered = new Registered();
                foreach (var value in values)
                {
                    registered.Own += value;
                    if (value > 10) ChangeLast();
                }
                return registered.Own;
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static void ChangeLast() => Registered.Last.Own *= 2;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillBased(int[] values)
            {
                var based = new Based();
                foreach (var value in values)
                {
                    based.Count++;
                    if (value > 10) Announced.Last.Bump();
                    based.Seen += based.Count;
                }
                return based.Seen;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillFluent(int[] values)
            {
                var bag = new Bag<int>();
                foreach (var value in values)
                {
                    bag.Add(value);
                    if (value > 10) bag.With(1).With(2).Count--;
                }
                return bag;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Bag<int> FillThroughReference(int[] values)
            {
                var bag = new Bag<int>();
                ref var count = ref bag.Count;
                foreach (var value in values)
                {
                    bag.Add(value);
                    if (value == 7) count--;
                }
                return bag;
            }

            // An enumerator must notice the change, and a loop by index must see the new count.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillWhileItIsRead(int[] values)
            {
                var list = new List<int>();
                foreach (var value in values) list.Add(value);
                for (var index = 0; index < list.Count && list.Count < 50; index++) if (list[index] > 12) list.Add(list[index] - 9);
                var seen = 0;
                try
                {
                    foreach (var value in list)
                    {
                        seen++;
                        if (value == 5) list.Add(value);
                    }
                }
                catch (InvalidOperationException) { seen += 1000; }
                return Mix(seen, Of(list));
            }

            // A list for each group, which the list of groups then has.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillGroups(int[] values)
            {
                var groups = new List<List<int>>();
                for (var rest = 0; rest < 3; rest++)
                {
                    var group = new List<int>();
                    foreach (var value in values) if (value % 3 == rest) group.Add(value);
                    groups.Add(group);
                }
                var hash = 0;
                foreach (var group in groups) hash = Mix(hash, Of(group));
                return hash;
            }

            // The value throws, once some are in the list.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillAndThrow(int[] values)
            {
                var bag = new Bag<int>();
                try
                {
                    foreach (var value in values) bag.Add(100 / (value - 9));
                }
                catch (DivideByZeroException) { return Mix(1, Of(bag)); }
                finally { bag.Version = -1; }
                return Of(bag);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillAndCatchEach(int[] values)
            {
                var bag = new Bag<int>();
                bag.Limit = 4;
                var failed = 0;
                foreach (var value in values)
                {
                    try { bag.Add(value); }
                    catch (InvalidOperationException) { failed += bag.Version; if (failed > 900) bag.Limit = 1000; }
                }
                return Mix(failed, Of(bag));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillOthers(int[] values)
            {
                var (set, queue, stack, sorted) = (new HashSet<int>(), new Queue<int>(), new Stack<int>(), new Dictionary<int, int>());
                var text = new System.Text.StringBuilder();
                foreach (var value in values)
                {
                    if (set.Add(value)) queue.Enqueue(value);
                    else if (stack.Count < 9) stack.Push(value);
                    sorted[value] = queue.Count;
                    text.Append((char)('a' + value));
                }
                var hash = Mix(set.Count, stack.Count);
                while (queue.Count > 0) hash = Mix(hash, queue.Dequeue());
                while (stack.Count > 0) hash = Mix(hash, stack.Pop());
                foreach (var pair in sorted) hash = Mix(hash, pair.Key * 31 + pair.Value);
                foreach (var letter in text.ToString()) hash = Mix(hash, letter);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillTwo(int[] values)
            {
                var (low, high) = (new List<int>(), new Bag<string>());
                foreach (var value in values)
                {
                    if (value < 10) low.Add(value);
                    else high.Add(value.ToString());
                }
                var hash = Mix(Of(low), high.Version);
                for (var index = 0; index < high.Count; index++) hash = Mix(hash, high.Items[index].Length);
                return hash;
            }

            // Left from the middle, back to the start of a loop around, and by a return.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillAndLeave(int[] values)
            {
                var bag = new Bag<int>();
                for (var round = 0; round < 4; round++)
                {
                    foreach (var value in values)
                    {
                        bag.Add(value);
                        if (value == 3) break;
                        if (value == 4 && round == 2) goto next;
                        if (bag.Count > 60) return Of(bag);
                    }
                    bag.Version += 7;
                next:;
                }
                return Of(bag);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FillAtomically(int[] values)
            {
                var bag = new Bag<int>();
                foreach (var value in values)
                {
                    bag.Add(value);
                    if (value > 10) Interlocked.Add(ref bag.Version, value);
                    if (value == 12) Volatile.Write(ref bag.Count, bag.Count - 1);
                }
                return Of(bag);
            }

            // The three below read a field into a local by hand, ahead of the loop and after a call few iterations make. The object
            // is another one after some of the calls, or none at all, or what is read is no object's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfAnotherOne(int[] values)
            {
                var (bag, other) = (Sized(3), Sized(50));
                var sum = 0;
                var count = bag.Count;
                for (var index = 0; index < values.Length; index++)
                {
                    if (values[index] > 10)
                    {
                        AddOne(bag);
                        (bag, other) = (other, bag);
                        count = bag.Count;
                    }
                    sum = Mix(sum, count);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumUntilItIsGone(int[] values)
            {
                var bag = Sized(3);
                var (sum, done) = (0, 0);
                try
                {
                    var count = bag.Count;
                    var total = SumWhileThere(bag, values, ref done);
                    sum = Mix(count, total);
                }
                catch (NullReferenceException) { sum = Mix(-7, done); }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumWhileThere(Bag<int> bag, int[] values, ref int done)
            {
                var there = bag;
                var sum = 0;
                var count = there.Count;
                for (var index = 0; index < values.Length; index++)
                {
                    if (values[index] > 10)
                    {
                        AddOne(there);
                        if (values[index] == 14) there = null;
                        count = there.Count;
                    }
                    sum += count;
                    done++;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumThroughReference(int[] values)
            {
                var pair = new Pair { Left = 2 };
                ref var left = ref pair;
                var sum = 0;
                var read = left.Left;
                for (var index = 0; index < values.Length; index++, pair = new Pair { Left = index * 3 })
                {
                    if (values[index] > 10)
                    {
                        Touch(ref left);
                        read = left.Left;
                    }
                    sum = Mix(sum, read);
                }
                return sum;
            }

            private static Bag<int> Sized(int count) => new() { Count = count };

            [MethodImpl(MethodImplOptions.NoInlining)] private static void AddOne(Bag<int> bag) => bag.Count++;

            [MethodImpl(MethodImplOptions.NoInlining)] private static void Touch(ref Pair pair) => pair.Left += 5;

            private static int Of(List<int> list)
            {
                var hash = list.Count;
                foreach (var value in list) hash = Mix(hash, value);
                return hash;
            }

            private static int Of(Bag<int> bag)
            {
                var hash = Mix(Mix(bag.Count, bag.Version), bag.Items.Length);
                for (var index = 0; index < bag.Count; index++) hash = Mix(hash, bag.Items[index]);
                return hash;
            }

            private static int OfText(List<string> list)
            {
                var hash = list.Count;
                foreach (var text in list) foreach (var letter in text) hash = Mix(hash, letter);
                return hash;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);
        }
        """;
}
