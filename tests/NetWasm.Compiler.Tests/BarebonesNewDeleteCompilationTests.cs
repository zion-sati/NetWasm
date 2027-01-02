// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// `new` of a class or an array calls malloc, and Delete runs the destructor and calls free.
public sealed class BarebonesNewDeleteCompilationTests
{
    // An allocator that counts what is still allocated. It gives memory that is not zero.
    private const string Counting = """
        extern unsigned char __heap_base;
        static unsigned char *next = &__heap_base;
        int live;
        void *malloc(__SIZE_TYPE__ size)
        {
            unsigned char *start = (unsigned char *)(((__SIZE_TYPE__)next + 15) & ~(__SIZE_TYPE__)15);
            next = start + size;
            for (__SIZE_TYPE__ i = 0; i < size; i++) start[i] = 0xcd;
            live++;
            return start;
        }
        void free(void *memory) { if (memory) live--; }
        int count(void) { return live; }
        """;

    private const string Program = """
        using NetWasm;
        using System.Runtime.InteropServices;

        public interface INamed { int Name(); }

        public class Node
        {
            public int Value;
            public Node Next;
            public Node(int value) { Value = value; }
            public virtual int Twice() => Value * 2;
            ~Node() { Log.Add(Value); }
        }

        public sealed class Leaf : Node, INamed
        {
            private readonly int[] _values;
            public Leaf(int value) : base(value) { _values = new int[value]; for (int i = 0; i < value; i++) _values[i] = i; }
            public override int Twice() { int sum = 0; foreach (int value in _values) sum += value; return sum; }
            public int Name() => 77;
            ~Leaf() { Log.Add(7); _values.Delete(); }
        }

        public class Plain { public long First; public object Second; public byte Third; }

        public struct Pair { public int Left; public string Right; }

        public static class Kept { public static readonly Plain One = new Plain { Third = 5 }; public static readonly int[] Row = { 1, 2, 3, 4 }; }

        public sealed class Block : System.IDisposable
        {
            private readonly byte[] _bytes = new byte[8];
            public int Length => _bytes.Length;
            public void Dispose() => this.Delete();
            ~Block() { _bytes.Delete(); }
        }

        public struct Scope : System.IDisposable
        {
            public static int Left;
            public void Dispose() => Left++;
        }

        public static class Log
        {
            public static int Digits;
            public static void Add(int digit) => Digits = Digits * 10 + digit;
        }

        public static unsafe class Entry
        {
            [DllImport("counting")] private static extern int count();

            // The base's destructor runs after the derived class's, whatever type the variable has.
            [UnmanagedCallersOnly(EntryPoint = "destructors")]
            public static int Destructors(int value)
            {
                Node node = new Leaf(value);
                INamed named = (INamed)node;
                int result = node.Twice() * 1000 + named.Name();
                named.Delete();
                new Node(3).Delete();
                Node none = null;
                none.Delete();
                Memory.Delete(none);
                return result * 1000 + Log.Digits;
            }

            [UnmanagedCallersOnly(EntryPoint = "list")]
            public static int List(int length)
            {
                Node first = null;
                for (int i = 1; i <= length; i++) first = new Node(i) { Next = first };
                int sum = 0;
                while (first != null)
                {
                    sum = sum * 10 + first.Twice() / 2;
                    Node next = first.Next;
                    first.Delete();
                    first = next;
                }
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "zero")]
            public static int Zero(int length)
            {
                Plain plain = new Plain();
                Pair[] pairs = new Pair[length];
                byte[] bytes = new byte[length * 3];
                int result = plain.First == 0 && plain.Second == null && plain.Third == 0 ? 1 : 0;
                foreach (Pair pair in pairs) if (pair.Left != 0 || pair.Right != null) result = 0;
                foreach (byte value in bytes) if (value != 0) result = 0;
                pairs[length - 1].Right = "text";
                pairs[length - 1].Left = pairs.Length + bytes.Length;
                result = result * 1000 + pairs[length - 1].Left + pairs[length - 1].Right.Length;
                plain.Delete(); pairs.Delete(); bytes.Delete();
                return result;
            }

            [UnmanagedCallersOnly(EntryPoint = "initializers")]
            public static int Initializers(int value)
            {
                int[] few = new int[] { 1, 2, value };
                int[] many = new int[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 };
                string[] names = new[] { "a", "bc", "def" };
                int[][] nested = new int[2][];
                nested[1] = few;
                int sum = names[2].Length * 1000 + nested[1][2];
                foreach (int item in many) sum += item;
                many[3] = 0;
                few.Delete(); many.Delete(); names.Delete(); nested.Delete();
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "finally")]
            public static int Finally(int value)
            {
                Node node = new Node(1);
                int result = 0;
                try
                {
                    for (int i = 0; i < 5; i++)
                    {
                        try { if (i == value) return result * 100 + 50; result += node.Value; }
                        finally { result += 10; }
                    }
                }
                finally { node.Delete(); Log.Add(2); }
                return result;
            }

            // Every way out of the method deletes the block, and the scope is no object.
            [UnmanagedCallersOnly(EntryPoint = "using")]
            public static int Using(int value)
            {
                int before = count();
                int result = Use(value);
                return (result * 10 + count() - before) * 10 + Scope.Left;
            }

            private static int Use(int value)
            {
                using Scope scope = new Scope();
                using Block block = new Block();
                if (value == 0) return block.Length;
                return block.Length + value;
            }

            // Nothing follows this handler: only the failed check leaves the loop, and it stops the program.
            [UnmanagedCallersOnly(EntryPoint = "endless")]
            public static int Endless(int value)
            {
                int[] values = new int[4];
                try { while (true) values[value] = value++; }
                finally { values.Delete(); }
            }

            [UnmanagedCallersOnly(EntryPoint = "native")]
            public static int Native(int size)
            {
                int* values = (int*)NativeMemory.Alloc((nuint)size * 4);
                values[size - 1] = size;
                NativeMemory.Clear(values, (nuint)(size - 1) * 4);
                int result = values[0] + values[size - 1];
                NativeMemory.Free(values);
                NativeMemory.Free(null);
                return result;
            }

            [UnmanagedCallersOnly(EntryPoint = "live")] public static int Live(int calls)
            {
                Node node = new Node(1);
                int one = count();
                node.Delete();
                return one * 10 + count();
            }

            // What a static field starts with is made with malloc too, not laid out as data.
            [UnmanagedCallersOnly(EntryPoint = "statics")] public static int Statics(int input)
            {
                int values = Kept.One.Third + Kept.Row[3];
                int before = count();
                Kept.One.Delete();
                Kept.Row.Delete();
                return (before - count()) * 100 + values;
            }

            // A row of nodes may be seen as a row of objects, and takes nodes alone all the same.
            [UnmanagedCallersOnly(EntryPoint = "store")] public static int Store(int kind)
            {
                Node[] nodes = new Node[1];
                Node[] leaves = new Leaf[1];
                object[] any = nodes;
                if (kind == 0) any[0] = new Leaf(3);
                else if (kind == 1) any[0] = "text";
                else if (kind == 2) leaves[0] = new Leaf(4);
                else if (kind == 3) leaves[0] = new Node(5);
                else { any[0] = null; leaves[0] = null; return 9; }
                return kind == 0 ? nodes[0].Value : leaves[0].Value;
            }

            // A literal is no memory of its own, and the program stops.
            [UnmanagedCallersOnly(EntryPoint = "literal")] public static int Literal(int kind)
            {
                object value = kind == 0 ? new Plain() : kind == 1 ? "first" : "last";
                value.Delete();
                return kind;
            }

            [UnmanagedCallersOnly(EntryPoint = "length")] public static int Length(int length)
            {
                byte[] values = new byte[length];
                int result = values.Length;
                values.Delete();
                return result;
            }

            [UnmanagedCallersOnly(EntryPoint = "index")] public static int Index(int index)
            {
                int[] values = new int[4];
                values[index] = 9;
                return values[index];
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void ObjectsAndArraysLiveUntilTheyAreDeleted(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, Program, optimization, target,
            ("counting", NativeTestArchive.Build(assets.Directory, "counting.c", Counting, target, "-fno-builtin")));

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["destructors", 5], ["list", 4], ["zero", 9], ["initializers", 6], ["finally", 9], ["finally", 2], ["using", 0], ["using", 3], ["endless", 0], ["native", 40], ["live", 0], ["statics", 0],
            ["length", 0], ["length", 1000], ["length", -1], ["index", 3], ["index", 4],
            ["store", 0], ["store", 1], ["store", 2], ["store", 3], ["store", 4],
            ["literal", 0], ["literal", 1], ["literal", 2]);

        // Twice 0 + 1 + 2 + 3 + 4, the name, then the digits of the destructors that ran: Leaf's, its base's and the other node's.
        Assert.Equal(["10077753", "4321", "1040", "3216", "55", "2250", "801", "1101", "trap", "40", "10", "209", "0", "1000", "trap", "9", "trap",
            "3", "trap", "4", "trap", "9", "0", "trap", "trap"], run.Results);
        Assert.Empty(run.Imports);
    }

    [Fact]
    public void AProgramMayDefineTheAllocatorItself()
    {
        using var assets = TestAssets.Create();
        const string source = """
            using NetWasm;
            using System.Runtime.InteropServices;

            public class Node { public int Value; }

            public static unsafe class Entry
            {
                [DllImport("user")] private static extern int borrow(int value);

                [DllImport("user")] private static extern byte* heap();

                private static nuint s_used;
                private static int s_live;

                [UnmanagedCallersOnly(EntryPoint = "malloc")] public static void* Allocate(nuint size)
                {
                    byte* start = heap() + s_used;
                    s_used += (size + 15) & ~(nuint)15;
                    s_live++;
                    return start;
                }

                [UnmanagedCallersOnly(EntryPoint = "free")] public static void Release(void* memory) { if (memory != null) s_live--; }

                [UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input)
                {
                    Node node = new Node { Value = input };
                    int result = node.Value * 100 + s_live * 10;
                    node.Delete();
                    return result + s_live;
                }

                [UnmanagedCallersOnly(EntryPoint = "shared")] public static int Shared(int input) => borrow(input) * 10 + s_live;
            }
            """;
        const string user = """
            void *malloc(__SIZE_TYPE__); void free(void *);
            static unsigned char memory[4096];
            unsigned char *heap(void) { return memory; }
            int borrow(int value) { volatile int *kept = malloc(4); *kept = value; int result = *kept; free((void *)kept); return result; }
            """;
        var compiled = Compile(assets, source, FinalWasmOptimization.Oz, WasmTarget.Wasm32,
            ("user", NativeTestArchive.Build(assets.Directory, "user.c", user, WasmTarget.Wasm32, "-fno-builtin")));

        var run = BarebonesModule.Call(compiled, assets.Directory, ["run", 7], ["shared", 5]);

        Assert.Equal(["710", "50"], run.Results);
        Assert.Contains("function malloc", run.Exports);
    }

    // A Debug build puts this free before emmalloc's own, which is weak.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheFreeOfADebugBuildOverwritesWhatItFrees(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        const string allocator = """
            static _Alignas(16) unsigned char memory[256];
            void *malloc(__SIZE_TYPE__ size) { return memory; }
            __SIZE_TYPE__ emmalloc_usable_size(void *block) { return sizeof(memory); }
            void emmalloc_free(void *block) { if (block) ((unsigned char *)block)[0] = 1; }
            extern __typeof(emmalloc_free) free __attribute__((weak, alias("emmalloc_free")));
            void *memset(void *block, int value, __SIZE_TYPE__ size)
            {
                for (__SIZE_TYPE__ i = 0; i < size; i++) ((volatile unsigned char *)block)[i] = value;
                return block;
            }
            """;
        const string body = "Node node = new Node { Value = 5 }; int before = node.Value; node.Delete(); return input == 0 ? before : node.Value;";
        var free = File.ReadAllText(Path.Combine(TestAssets.FindRepositoryRoot(), "src", "NetWasm.Runtime", "barebones_overwriting_free.c"));

        var compiled = Compile(assets, "using NetWasm;\n" + Source(body), FinalWasmOptimization.O0, target,
            ("NetWasm.Allocator", NativeTestArchive.Build(assets.Directory, "free.c", free, target, "-fno-builtin")),
            ("NetWasm.Allocator", NativeTestArchive.Build(assets.Directory, "allocator.c", allocator, target, "-fno-builtin")));

        Assert.Equal(["5", "-572662307"], BarebonesModule.Call(compiled, assets.Directory, ["run", 0], ["run", 1]).Results);
    }

    // `new` alone calls malloc alone, and a program without `new` neither.
    [Fact]
    public void AProgramPaysForWhatItCalls()
    {
        using var assets = TestAssets.Create();
        const string only = "extern unsigned char __heap_base; void *malloc(__SIZE_TYPE__ size) { return &__heap_base; }";

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, Source("s_node = new Node(); return s_node.Value;"), FinalWasmOptimization.Oz,
            WasmTarget.Wasm32, ("only", NativeTestArchive.Build(assets.Directory, "only.c", only, WasmTarget.Wasm32))));
        Assert.True(failure.Message.Contains("'malloc' alone", StringComparison.Ordinal), failure.Message);

        var without = Compile(assets, Source("return input;"), FinalWasmOptimization.Oz, WasmTarget.Wasm32);
        Assert.InRange(without.ApplicationModule.Length, 1, 100);
    }

    private static string Source(string body) => $$"""
        public class Node { public int Value; }
        public static class Entry { private static Node s_node; public static int Run(int input) { {{body}} } }
        """ + BarebonesModule.Exports;

    private static CompilationResult Compile(TestAssets assets, string source, FinalWasmOptimization optimization, WasmTarget target,
        params (string Library, string Path)[] archives)
    {
        var library = assets.CompileBarebonesLibrary();
        return BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesNewDelete", source, library), [library],
            optimization, target, archives);
    }
}
