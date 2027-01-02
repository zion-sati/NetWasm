// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Structs passed to and returned by interface and abstract methods, which the caller keeps in registers: with one receiver and
// with several, by constrained calls, from arrays through IList and awaited, with references a collection has to find.
public sealed class DispatchedStructCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.None, InProcess)]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void TheirFieldsArriveAsOnDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("DispatchedStructs", "NetWasm.Correctness.DispatchedStructs", Source, [.. Enumerable.Range(0, 24)])
        {
            Optimization = optimization,
            ReportAllMismatches = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Buffers;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.DispatchedStructs;

        public struct Entry
        {
            public string Name;
            public int Count;
            public object Tag;

            public Entry(string name, int count, object tag)
            {
                Name = name;
                Count = count;
                Tag = tag;
            }

            public override string ToString() => Name + Count + Tag;
        }

        public struct Small
        {
            public sbyte Low;
            public short High;
        }

        public interface IStore
        {
            Entry Get(int index);
            string Put(Entry entry, int index);
            Small Shrink(Small small);
            Entry Next { get; }
            Entry Twice(Entry entry) => new(entry.Name + entry.Name, entry.Count * 2, entry.Tag);
        }

        public sealed class First : IStore
        {
            public Entry Kept = new("f", 1, "g");
            public Entry Get(int index) => new("first" + index, index, new string('t', 3));
            public string Put(Entry entry, int index) { Kept = entry; return "f" + entry + index; }
            public Small Shrink(Small small) => new() { Low = (sbyte)(small.Low - 100), High = (short)(small.High - 30000) };
            public Entry Next => Kept;
        }

        public sealed class Second : IStore
        {
            public Entry Get(int index) => index < 0 ? throw new ArgumentOutOfRangeException(nameof(index)) : new(null, -index, null);
            public string Put(Entry entry, int index) => "s" + index + entry;
            public Small Shrink(Small small) => small;
            public Entry Next => new("next", 7, 8);
            Entry IStore.Twice(Entry entry) => entry;
        }

        public struct Third : IStore
        {
            public int Calls;
            public Entry Get(int index) { Calls++; return new("third", Calls, index); }
            public string Put(Entry entry, int index) { Calls += index; return "t" + entry + Calls; }
            public Small Shrink(Small small) => new() { Low = -1, High = small.Low };
            public Entry Next => new("t", Calls, null);
        }

        public abstract class Maker
        {
            public abstract Entry Make(Entry from, string text);
            public abstract Memory<byte> Rent(int size);
        }

        public sealed class PlainMaker : Maker
        {
            public override Entry Make(Entry from, string text) => new(text, from.Count + 1, from.Name);
            public override Memory<byte> Rent(int size) => new byte[size];
        }

        public sealed class OddMaker : Maker
        {
            public override Entry Make(Entry from, string text) => from.Count % 2 == 0 ? from : new(text + text, 0, null);
            public override Memory<byte> Rent(int size) => new byte[size + 4].AsMemory(2, size);
        }

        public interface ISource
        {
            ValueTask<Entry> Read(Entry before);
        }

        public sealed class ReadySource : ISource
        {
            public ValueTask<Entry> Read(Entry before) => new(new Entry("ready" + before.Name, before.Count + 1, before.Tag));
        }

        public sealed class AsyncSource : ISource
        {
            public async ValueTask<Entry> Read(Entry before)
            {
                await Task.CompletedTask;
                return new Entry("late" + before.Name, before.Count + 2, before.Tag);
            }
        }

        public sealed class Holder
        {
            public Entry Field;
            public Memory<byte> Memory;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                IStore store = (input % 3) switch { 0 => new First(), 1 => new Second(), _ => new Third() };
                Maker maker = input % 2 == 0 ? new PlainMaker() : new OddMaker();
                string text = (input / 3) switch
                {
                    0 => Results(store, input),
                    1 => Arguments(store, input),
                    2 => Constrained(new Third { Calls = input }, store),
                    3 => Abstract(maker, input),
                    4 => Lists(input % 2 == 0 ? new[] { new Entry("x", 1, null), new Entry("y", 2, "z") } : new List<Entry> { new("v", 3, 4), new("w", 5, null) }),
                    5 => Awaited(input % 2 == 0 ? new ReadySource() : new AsyncSource(), input).GetAwaiter().GetResult(),
                    6 => Buffers(input % 2 == 0 ? new ArrayBufferWriter<byte>() : new ArrayBufferWriter<byte>(3), input),
                    _ => Failing(store, input % 3 == 1 ? -1 : 2),
                };
                int hash = text.Length;
                foreach (char character in text) hash = hash * 31 + character;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Garbage(int count)
            {
                string text = "";
                for (int i = 0; i < count; i++) text = new string((char)('a' + i), 4) + text;
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Entry Pass(IStore store, int index) => store.Get(index);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Results(IStore store, int index)
            {
                Entry entry = store.Get(index);
                string garbage = Garbage(3);
                var holder = new Holder { Field = store.Get(index + 1) };
                var array = new Entry[2];
                array[1] = store.Next;
                Entry passed = Pass(store, 9);
                Small small = store.Shrink(new Small { Low = -128, High = -32768 });
                return entry.Name + entry.Tag + garbage + holder.Field + array[1] + passed.Count + passed.Name + small.Low + small.High;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Arguments(IStore store, int index)
            {
                string text = store.Put(new Entry("made" + index, index, Garbage(1)), index);
                Entry entry = new("local", 2, Garbage(2));
                text += store.Put(entry, Garbage(2).Length);
                text += store.Put(store.Get(3), 4) + store.Twice(store.Twice(entry));
                entry.Count++;
                return text + store.Put(entry, index > 3 ? 1 : 2) + store.Next;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Constrained<T>(T own, IStore other) where T : IStore
            {
                Entry entry = own.Get(5);
                string text = own.Put(entry, 2) + own.Next;
                return text + other.Put(own.Get(6), 1) + own.Shrink(new Small { Low = 9 }).High + own.Twice(entry);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Abstract(Maker maker, int index)
            {
                Entry entry = maker.Make(new Entry("a", index, null), Garbage(1));
                for (int i = 0; i < 3; i++) entry = maker.Make(entry, "i" + i);
                var holder = new Holder { Memory = maker.Rent(5) };
                Memory<byte> memory = maker.Rent(index);
                memory.Span.Fill(3);
                return entry.ToString() + holder.Memory.Length + memory.Length + memory.Span[index - 1];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Lists(IList<Entry> list)
            {
                string text = "";
                foreach (Entry entry in list) text += entry.Name + entry.Tag;
                list[0] = new Entry(Garbage(1), 6, list[1].Name);
                for (int i = 0; i < list.Count; i++) text += list[i];
                return text + list.Count;
            }

            private static async Task<string> Awaited(ISource source, int index)
            {
                Entry entry = await source.Read(new Entry("q", index, Garbage(1)));
                entry = await source.Read(entry);
                return entry + (await source.Read(new Entry(entry.Name, 0, null))).Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Buffers(IBufferWriter<byte> writer, int count)
            {
                Span<byte> span = writer.GetSpan(4);
                span[0] = 65;
                writer.Advance(1);
                Memory<byte> memory = writer.GetMemory(count);
                memory.Span[0] = 66;
                writer.Advance(1);
                writer.Write("cd"u8);
                return string.Join(",", ((ArrayBufferWriter<byte>)writer).WrittenSpan.ToArray()) + (memory.Length >= count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Failing(IStore store, int index)
            {
                Entry entry = new("before", 1, null);
                try
                {
                    entry = store.Get(index);
                }
                catch (ArgumentOutOfRangeException exception)
                {
                    return entry + exception.ParamName;
                }
                return entry.Name + entry.Count;
            }
        }
        """;
}
