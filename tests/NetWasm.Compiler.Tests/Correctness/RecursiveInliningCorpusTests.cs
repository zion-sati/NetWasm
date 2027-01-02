// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Threading.Tasks;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Small recursive methods, which O1 to O3 inline into themselves twice, against desktop .NET: recursion by one and by
// several calls, through another method, with exchanged and nested arguments, by reference, over structures, open types
// and virtual calls, in loops, with allocations, with try blocks at every level and with exceptions out of any of them;
// and methods whose last call is of themselves, alone or after another, which become loops where they are static.
public sealed class RecursiveInliningCorpusTests(CorrectnessTestRunner runner)
{
    private const int Shapes = 27;
    private const string EntryPoint = "NetWasm.Correctness.RecursiveInlining.EntryPoint";

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    // The methods with try blocks are inlined too where the compile asks for it.
    [InlineData(FinalWasmOptimization.O3, true)]
    public void RecursiveMethodsMatchDesktop(FinalWasmOptimization optimization, bool inlinesProtected = false) =>
        runner.Run(new(
            "RecursiveInliningCorpus",
            "NetWasm.Correctness.RecursiveInlining",
            Source,
            [.. Enumerable.Range(0, Shapes)])
        {
            Optimization = optimization,
            InlineProtectedMethods = inlinesProtected,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // Each recursive call becomes a copy of the body, and so does each call of that copy: n calls become n times n times
    // n. Under a policy that weighs size, and where the method asks not to be inlined or is large, they stay as they are.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, "Fibonacci", "Fibonacci", 8)]
    [InlineData(FinalWasmOptimization.O3, "Nodes", "Nodes", 8)]
    [InlineData(FinalWasmOptimization.O3, "Down", "Down", 1)]
    [InlineData(FinalWasmOptimization.O3, "Kept", "Kept", 2)]
    [InlineData(FinalWasmOptimization.O3, "Large", "Large", 2)]
    [InlineData(FinalWasmOptimization.Oz, "Fibonacci", "Fibonacci", 2)]
    [InlineData(FinalWasmOptimization.Oz, "Nodes", "Nodes", 2)]
    [InlineData(FinalWasmOptimization.O0, "Fibonacci", "Fibonacci", 2)]
    public void ASmallMethodHoldsTwoLevelsOfItself(
        FinalWasmOptimization optimization, string method, string callee, int calls)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RecursiveInliningShape", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], EntryPoint, "Run", [], Optimization: optimization));

        var body = Assert.Single(result.Program.Methods.Values, candidate =>
            candidate.Method.DeclaringType.FullName == EntryPoint && candidate.Method.Definition.Name == method).Body!;
        Assert.Equal(calls, body.Instructions.Count(instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var called } &&
            called.DeclaringType.FullName == EntryPoint && called.Definition.Name == callee));
    }

    // The deepest recursion a small stack holds when every level has a frame. The method inlined into itself gets at least
    // as deep: a frame grows with the copies it holds, and there is one for three levels.
    [Fact]
    public async Task InliningAMethodIntoItselfRecursesNoLessDeep()
    {
        using var assets = TestAssets.Create();
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, DepthSource),
            ManagedExecutableCompletionShape.Synchronous, optimization: FinalWasmOptimization.O3,
            compilerOptimization: FinalWasmOptimization.O3);

        async Task<bool> Finishes(string shape, int depth)
        {
            var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
                assets.Root, "-W", "max-wasm-stack=131072", "--env", $"SHAPE={shape}", "--env", $"DEPTH={depth}", component);
            if (exitCode == 0)
            {
                Assert.Equal($"{shape} {depth}", output.Trim());
                return true;
            }
            Assert.Contains("call stack exhausted", error, StringComparison.Ordinal);
            return false;
        }

        foreach (var shape in (string[])["Sum", "Walk", "Four"])
        {
            var (deep, tooDeep) = (100, 200);
            while (await Finishes("Kept" + shape, tooDeep)) (deep, tooDeep) = (tooDeep, tooDeep * 2);
            while (tooDeep - deep > deep / 16)
            {
                var middle = (deep + tooDeep) / 2;
                if (await Finishes("Kept" + shape, middle)) deep = middle;
                else tooDeep = middle;
            }

            Assert.True(await Finishes(shape, deep), $"{shape} does not reach the {deep} levels it has without inlining.");
        }
    }

    // A static method whose last call is of itself takes one frame at the optimizing levels, also where it calls itself
    // before that, is generic, or is in a cycle with another method, so a million levels fit a small stack.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public async Task AMethodThatCallsItselfLastTakesOneFrame(FinalWasmOptimization optimization)
    {
        const int Depth = 1_000_000;
        using var assets = TestAssets.Create();
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, DepthSource),
            ManagedExecutableCompletionShape.Synchronous, optimization: optimization, compilerOptimization: optimization);

        foreach (var shape in (string[])["Last", "Split", "Visit", "Swap", "Cycle"])
        {
            var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
                assets.Root, "-W", "max-wasm-stack=131072", "--env", $"SHAPE={shape}", "--env", $"DEPTH={Depth}", component);
            Assert.True(exitCode == 0, $"{shape}: {error}");
            Assert.Equal($"{shape} {Depth}", output.Trim());
        }
    }

    private const string DepthSource = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        public static class Program
        {
            private sealed class Node { public Node Next; public int Value; }

            public static int Main()
            {
                var shape = Environment.GetEnvironmentVariable("SHAPE");
                var depth = int.Parse(Environment.GetEnvironmentVariable("DEPTH"));
                Node list = null;
                for (var i = 0; i < depth; i++) list = new Node { Next = list, Value = 1 };
                var levels = shape switch
                {
                    "Sum" => Sum(depth),
                    "KeptSum" => KeptSum(depth),
                    "Walk" => Walk(list),
                    "KeptWalk" => KeptWalk(list),
                    "Four" => (int)Four(depth, 0, 0, 0),
                    "Last" => Last(depth, 0),
                    "Split" => Split(0, depth),
                    "Visit" => Visit(list),
                    "Swap" => Swap("", "a", depth).Length + depth,
                    "Cycle" => Often(depth, 0),
                    _ => (int)KeptFour(depth, 0, 0, 0),
                };
                Console.WriteLine(shape + " " + levels);
                return 0;
            }

            private static int Sum(int n) => n == 0 ? 0 : Sum(n - 1) + 1;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int KeptSum(int n) => n == 0 ? 0 : KeptSum(n - 1) + 1;

            private static int Walk(Node node) => node == null ? 0 : node.Value + Walk(node.Next);
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int KeptWalk(Node node) => node == null ? 0 : node.Value + KeptWalk(node.Next);

            private static long Four(int n, long b, long c, long d) => n == 0 ? b : Four(n - 1, c, d, b) + 1;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long KeptFour(int n, long b, long c, long d) => n == 0 ? b : KeptFour(n - 1, c, d, b) + 1;

            private static int s_levels;

            private static int Last(int n, int total) => n == 0 ? total : Last(n - 1, total + 1);

            // The calls of a quicksort whose pivot is always the smallest, and of a walk of a tree that is a list.
            private static int Split(int low, int high) { s_levels = 0; Sort(low, high); return s_levels; }
            private static void Sort(int low, int high)
            {
                if (low >= high) return;
                s_levels++;
                Sort(low, low);
                Sort(low + 1, high);
            }

            private static int Visit(Node list) { s_levels = 0; Tree(list); return s_levels; }
            private static void Tree(Node node)
            {
                if (node == null) return;
                Tree(null);
                s_levels += node.Value;
                Tree(node.Next);
            }

            private static T Swap<T>(T a, T b, int n) => n == 0 ? a : Swap(b, a, n - 1);

            // Calls the other method of the cycle once in 100,000 levels.
            private static int Often(int n, int total) =>
                n == 0 ? total : n % 100_000 == 1 ? Seldom(n - 1, total + 1) : Often(n - 1, total + 1);
            private static int Seldom(int n, int total) => n == 0 ? total : Often(n - 1, total + 1);
        }
        """;

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Text;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.RecursiveInlining;

        public sealed class Node
        {
            public Node Left, Right;
            public int Value;

            // Calls itself last, on another object.
            public long Follow(long total) => Left == null ? total + Value : Left.Follow(total * 3 + Value);
        }

        public sealed class Counter
        {
            private int _seen;

            // Calls itself last, on the same object.
            public long Down(int n, long total)
            {
                _seen += n;
                return n == 0 ? total + _seen : Down(n - 1, total * 3 + n);
            }
        }

        public struct Stepper
        {
            public int Sum;
            public string Text;

            public int Step(int n)
            {
                Sum = Sum * 5 + n;
                Text += n;
                return n == 0 ? Sum + Text.Length : Step(n - 1);
            }
        }

        public static class Pairs<T>
        {
            public static T Last(T a, T b, int n) => n <= 0 ? a : Last(b, a, n - 1);
        }

        public struct Pair
        {
            public long A;
            public string B;
            public Pair(long a, string b) { A = a; B = b; }
        }

        public abstract class Expression
        {
            public abstract int Evaluate(int x);
        }

        public sealed class Constant(int value) : Expression
        {
            public override int Evaluate(int x) => value * x;
        }

        public sealed class Sum(Expression left, Expression right) : Expression
        {
            public override int Evaluate(int x) => left.Evaluate(x) + right.Evaluate(x + 1);
        }

        public static class EntryPoint
        {
            private static readonly StringBuilder s_log = new();
            private static int s_calls;

            // One input is one shape in all its modes.
            public static int Run(int shape)
            {
                s_log.Clear();
                s_calls = 0;
                for (var mode = 0; mode < 6; mode++)
                {
                    try { s_log.Append(Shape(shape, mode)); }
                    catch (Exception error) { s_log.Append(Kind(error)); }
                    s_log.Append('|').Append(s_calls).Append('|');
                }
                var hash = 17;
                foreach (var c in s_log.ToString()) hash = hash * 31 + c;
                return hash;
            }

            // The program holds no type names, so each type it expects is asked for.
            private static string Kind(Exception error) => error switch
            {
                NullReferenceException => "null",
                DivideByZeroException => "divide",
                FormatException => "format" + error.Message,
                ArgumentException => "argument" + error.Message,
                TimeoutException => "timeout" + error.Message,
                InvalidOperationException => "invalid" + error.Message,
                _ => "other",
            };

            public static int Trace() => s_calls * 1000 + s_log.Length;

            private static string Shape(int shape, int mode)
            {
                switch (shape)
                {
                    case 0: return Fibonacci(mode * 3).ToString();
                    case 1: return Nodes(Build(mode)).ToString();
                    case 2: return Even(mode).ToString() + Odd(mode) + Even(mode + 101);
                    case 3: return Down(mode * 7).ToString();
                    case 4: return Kept(mode + 6).ToString();
                    case 5: return Large(mode + 4, mode).ToString();
                    case 6: Hanoi(mode, 'a', 'b', 'c'); return "";
                    case 7: return Ackermann(mode % 3, mode).ToString() + McCarthy(mode * 30);
                    case 8: var total = mode; Add(mode + 3, ref total); return total.ToString();
                    case 9: var pair = Fold(new Pair(mode, "s"), mode + 2); return pair.A + pair.B;
                    case 10: return Repeat(mode % 2 == 0 ? "x" : null, mode).Count.ToString() + Repeat(mode, mode).Count + Repeat(new Pair(1, "y"), mode)[0].B;
                    case 11: return Tree(mode).Evaluate(mode - 2).ToString();
                    case 12: Permute(new[] { 'p', 'q', 'r', 's' }, mode % 4); return "";
                    case 13: return Value(Build(mode), mode).ToString();
                    case 14: return ThrowsAt(5, mode).ToString();
                    case 15: return Finally(5, mode).ToString();
                    case 16: return Catch(6, mode).ToString();
                    case 17: return Filter(4, mode).ToString();
                    case 18: return Later(mode).GetAwaiter().GetResult().ToString();
                    case 20: var counter = new Counter(); return counter.Down(mode * 5, mode).ToString() + counter.Down(3, 1);
                    case 21: return Build(mode + 1).Follow(mode).ToString();
                    case 22: var items = new int[mode * 9]; for (var i = 0; i < items.Length; i++) items[i] = (i * 7919 + mode) % 31; Sort(items, 0, items.Length - 1); return string.Join(",", items);
                    case 23: Visit(Build(mode + 2)); return "";
                    case 24: var stepper = new Stepper { Sum = mode, Text = "t" }; return stepper.Step(mode * 4) + "," + stepper.Sum + stepper.Text;
                    case 25: return Swap("a", "b", mode) + Swap(mode, 7, mode + 1) + Swap(new Pair(mode, "p"), new Pair(2, "q"), mode).B + Pairs<string>.Last("c", "d", mode) + Pairs<long>.Last(5, mode, mode);
                    case 26: return Ping(mode * 7, 1).ToString() + Pong(mode * 5, 2);
                    default: return Gcd(mode * 84, 36) + "," + Sign(mode - 3) + "," + Halve(1L << (mode * 9), 0.5);
                }
            }

            private static int Fibonacci(int n) => n < 2 ? n : Fibonacci(n - 1) + Fibonacci(n - 2);

            private static int Nodes(Node node) => node == null ? 0 : 1 + Nodes(node.Left) + Nodes(node.Right);

            private static Node Build(int depth) =>
                depth == 0 ? null : new Node { Left = Build(depth - 1), Right = Build(depth - 2 < 0 ? 0 : depth - 2), Value = depth };

            private static bool Even(int n) => n == 0 || Odd(n - 1);
            private static bool Odd(int n) => n != 0 && Even(n - 1);

            private static int Down(int n) => n <= 0 ? n : Down(n - 1) + n;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Kept(int n) => n < 2 ? n : Kept(n - 1) + Kept(n - 2);

            private static long Large(int n, int seed)
            {
                if (n <= 0) return seed;
                var a = seed * 3 + n; var b = (seed ^ n) * 5; var c = (a - b) % 7; var d = (a + b) % 11;
                var left = Large(n - 1, a - c); var right = Large(n - 2, b + d);
                return left * 3 + right * 5 + c * d - a + b;
            }

            private static void Hanoi(int n, char from, char to, char over)
            {
                if (n == 0) return;
                Hanoi(n - 1, from, over, to);
                s_log.Append(from).Append(to);
                Hanoi(n - 1, over, to, from);
            }

            private static int Ackermann(int m, int n) =>
                m == 0 ? n + 1 : n == 0 ? Ackermann(m - 1, 1) : Ackermann(m - 1, Ackermann(m, n - 1));

            private static int McCarthy(int n) => n > 100 ? n - 10 : McCarthy(McCarthy(n + 11));

            private static void Add(int n, ref int total)
            {
                if (n == 0) return;
                total += n;
                Add(n - 1, ref total);
                total ^= n;
            }

            private static Pair Fold(Pair pair, int n) => n == 0 ? pair : Fold(new Pair(pair.A * 2 + n, pair.B + n), n - 1);

            private static List<T> Repeat<T>(T value, int n)
            {
                if (n == 0) return new List<T> { value };
                var list = Repeat(value, n - 1);
                list.Add(value);
                return list;
            }

            private static Expression Tree(int n) => n == 0 ? new Constant(3) : new Sum(Tree(n - 1), new Constant(n));

            private static void Permute(char[] items, int start)
            {
                if (start == items.Length) { s_log.Append(items).Append(' '); return; }
                for (var i = start; i < items.Length; i++)
                {
                    (items[start], items[i]) = (items[i], items[start]);
                    Permute(items, start + 1);
                    (items[start], items[i]) = (items[i], items[start]);
                }
            }

            // A null node ends the walk with a NullReferenceException.
            private static int Value(Node node, int n) => n == 1 ? node.Value : Value(node.Left, n - 1) + node.Value;

            private static int ThrowsAt(int n, int level)
            {
                s_calls++;
                if (n == level) throw new InvalidOperationException("level " + level);
                return n == 0 ? 0 : ThrowsAt(n - 1, level) + 1;
            }

            private static int Finally(int n, int level)
            {
                try { return n == 0 ? 0 : n == level ? throw new ArgumentException("finally") : Finally(n - 1, level) + n; }
                finally { s_log.Append(n); }
            }

            private static int Catch(int n, int level)
            {
                if (n == level) throw new FormatException("level" + n);
                if (n == 0) return 1;
                try { return Catch(n - 1, level) * 2; }
                catch (FormatException error) when (n % 2 == 0) { s_log.Append(n).Append(error.Message); return n; }
            }

            private static int Filter(int n, int level)
            {
                try { return n == 0 ? 10 / (level - 2) : Filter(n - 1, level) + 1; }
                catch (DivideByZeroException) when (Note(n)) { return -n; }
            }

            private static bool Note(int n) { s_log.Append('f').Append(n); return n == 3; }

            private static async Task<int> Later(int n)
            {
                if (n == 0) return 1;
                if (n == 4) throw new TimeoutException("later");
                await Task.CompletedTask;
                return await Later(n - 1) * 2 + n;
            }

            private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

            // A call of itself, then one last.
            private static void Sort(int[] items, int low, int high)
            {
                if (low >= high) return;
                var pivot = items[(low + high) / 2]; var i = low; var j = high;
                while (i <= j)
                {
                    while (items[i] < pivot) i++;
                    while (items[j] > pivot) j--;
                    if (i <= j) { (items[i], items[j]) = (items[j], items[i]); i++; j--; }
                }
                Sort(items, low, j);
                Sort(items, i, high);
            }

            private static void Visit(Node node)
            {
                if (node == null) return;
                Visit(node.Left);
                s_log.Append(node.Value);
                Visit(node.Right);
            }

            private static T Swap<T>(T a, T b, int n) => n == 0 ? a : Swap(b, a, n - 1);

            // A cycle of two, one of which also calls itself last.
            private static long Ping(int n, long total) => n <= 0 ? total : n % 3 == 0 ? Pong(n - 1, total * 2) : Ping(n - 1, total + n);
            private static long Pong(int n, long total) => n <= 0 ? -total : Ping(n - 1, total * 3 + n);

            private static int Sign(int n) => n < 0 ? -Sign(-n) : n == 0 ? 0 : 1;

            private static double Halve(long n, double by) => n <= 1 ? n : Halve(n / 2, by) * by + 1;
        }
        """;
}
