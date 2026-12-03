// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A program that cannot observe which objects a monitor holds enters and exits monitors without recording them: every
// exit is a lock statement's or one its method's own entry of the same argument precedes, and nothing asks IsEntered.
// Each program answers as desktop .NET does, and records the objects it enters exactly where it can observe them.
public sealed class MonitorOwnershipCompilationTests
{
    private static readonly Dictionary<string, (string Source, bool Records)> Programs = new()
    {
        // Lock statements in sequence, nested, in a loop and around a throw, a lock on null, and an argument's entry and
        // exit on every path through a method without loops.
        ["paired"] = ("""
            using System;
            using System.Threading;
            public sealed class Counter
            {
                private int _count;
                public void Add(int value)
                {
                    Monitor.Enter(this);
                    if (value > 0) _count += value;
                    Monitor.Exit(this);
                }
                public int Count => _count;
            }
            public static class EntryPoint
            {
                private static readonly object Gate = new();
                private static readonly object Other = new();
                public static int Run(int input)
                {
                    var total = 0;
                    lock (Gate) { total += input; }
                    lock (Other) { total += 1; lock (Gate) { total += 2; } }
                    for (var i = 0; i < 3; i++) lock (Gate) { total += i; }
                    try { lock (Gate) { if (input > 0) throw new InvalidOperationException(); } }
                    catch (InvalidOperationException) { total += 100; }
                    try { lock ((object)null!) { total += 5000; } }
                    catch (ArgumentNullException) { total += 1000; }
                    var counter = new Counter();
                    counter.Add(input);
                    counter.Add(-1);
                    return total + counter.Count * 10000;
                }
            }
            """, false),
        // An exit inside the lock leaves the finally's exit nothing to exit.
        ["exit inside the lock"] = ("""
            using System.Threading;
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var gate = new object();
                    var result = 0;
                    try { lock (gate) { Monitor.Exit(gate); result += 1; } }
                    catch (SynchronizationLockException) { result += 10; }
                    return input + result;
                }
            }
            """, true),
        // Exit named by a delegate, not called.
        ["exit through a delegate"] = ("""
            using System;
            using System.Threading;
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var gate = new object();
                    Action<object> exit = Monitor.Exit;
                    var result = 0;
                    lock (gate) { result += 1; }
                    Monitor.Enter(gate);
                    exit(gate);
                    try { exit(gate); } catch (SynchronizationLockException) { result += 10; }
                    return input + result;
                }
            }
            """, true),
        ["pulse outside the lock"] = ("""
            using System.Threading;
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var gate = new object();
                    var result = 0;
                    lock (gate) { result += 1; }
                    try { Monitor.Pulse(gate); } catch (SynchronizationLockException) { result += 10; }
                    lock (gate) { Monitor.PulseAll(gate); result += 100; }
                    return input + result;
                }
            }
            """, true),
        // An iterator's lock across a yield exits from a finally of its own, which names the object through fields.
        ["yield inside the lock"] = ("""
            using System.Collections.Generic;
            public static class EntryPoint
            {
                private static readonly object Gate = new();
                private static IEnumerable<int> Items(int count)
                {
                    lock (Gate) { for (var i = 0; i < count; i++) yield return i + 1; }
                }
                public static int Run(int input)
                {
                    var total = 0;
                    foreach (var item in Items(3)) total += item;
                    using (var items = Items(5).GetEnumerator()) { items.MoveNext(); total += items.Current * 10; }
                    lock (Gate) { total += 100; }
                    return input + total;
                }
            }
            """, true),
        // An entry only some paths make, and an exit after the entry's own exit.
        ["exit not preceded"] = ("""
            using System.Threading;
            public sealed class Gatekeeper
            {
                public int Maybe(int value)
                {
                    if (value > 100) Monitor.Enter(this);
                    try { Monitor.Exit(this); return 1; }
                    catch (SynchronizationLockException) { return 10; }
                }
                public int Twice()
                {
                    Monitor.Enter(this);
                    Monitor.Exit(this);
                    try { Monitor.Exit(this); return 100; }
                    catch (SynchronizationLockException) { return 1000; }
                }
            }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var keeper = new Gatekeeper();
                    return input + keeper.Maybe(input) + keeper.Twice();
                }
            }
            """, true),
        // Synchronized methods, instance and static, generic, returning nothing, a struct and a type argument, and
        // one throwing: each holds its monitor, and nothing can observe that.
        ["synchronized"] = ("""
            using System;
            using System.Runtime.CompilerServices;
            public struct Point { public int X; public int Y; }
            public sealed class Account
            {
                private int _balance;
                [MethodImpl(MethodImplOptions.Synchronized)]
                public void Deposit(int amount)
                {
                    if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
                    _balance += amount;
                }
                [MethodImpl(MethodImplOptions.Synchronized)]
                public int Balance() => _balance;
                [MethodImpl(MethodImplOptions.Synchronized)]
                public Point Corner(int x)
                {
                    if (x > 10) return new Point { X = x, Y = 1 };
                    return new Point { X = 1, Y = x };
                }
                [MethodImpl(MethodImplOptions.Synchronized)]
                public static int Twice(int value)
                {
                    var total = 0;
                    for (var i = 0; i < 2; i++) total += value;
                    return total;
                }
            }
            public static class Registry<T>
            {
                private static T? s_last;
                [MethodImpl(MethodImplOptions.Synchronized)]
                public static T Swap(T value)
                {
                    var last = s_last!;
                    s_last = value;
                    return last;
                }
            }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var account = new Account();
                    account.Deposit(input);
                    account.Deposit(2);
                    try { account.Deposit(-1); } catch (ArgumentOutOfRangeException) { account.Deposit(100); }
                    var corner = account.Corner(input);
                    Registry<string>.Swap("a");
                    var swapped = Registry<string>.Swap("bc").Length;
                    Registry<int>.Swap(7);
                    return account.Balance() + corner.X * 1000 + corner.Y * 10000 + Account.Twice(3) * 100000 +
                        swapped * 1000000 + Registry<int>.Swap(0) * 10000000;
                }
            }
            """, false),
        // What a synchronized method holds, as desktop answers: its object, its type, its exact instantiation, not
        // after it returns or throws, not in its iterator's MoveNext, and once however often its loop branches back to
        // its first instruction.
        ["synchronized observed"] = ("""
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using System.Threading;
            public sealed class Box
            {
                [MethodImpl(MethodImplOptions.Synchronized)]
                public bool Held() => Monitor.IsEntered(this);
                [MethodImpl(MethodImplOptions.Synchronized)]
                public int Throws(int x)
                {
                    if (x > 0) throw new InvalidOperationException();
                    return x;
                }
                [MethodImpl(MethodImplOptions.Synchronized)]
                public IEnumerable<bool> Items() { yield return Monitor.IsEntered(this); }
                [MethodImpl(MethodImplOptions.Synchronized)]
                public static bool StaticHeld() => Monitor.IsEntered(typeof(Box));
                [MethodImpl(MethodImplOptions.Synchronized)]
                public static int Countdown(int value)
                {
                    do { value -= 3; } while (value > 0);
                    return value;
                }
            }
            public static class Generic<T>
            {
                [MethodImpl(MethodImplOptions.Synchronized)]
                public static bool Held() => Monitor.IsEntered(typeof(Generic<T>)) && !Monitor.IsEntered(typeof(Generic<string>));
            }
            public static class EntryPoint
            {
                private static int Bit(bool value, int bit) => value ? 1 << bit : 0;
                public static int Run(int input)
                {
                    var box = new Box();
                    var result = Bit(box.Held(), 0) + Bit(!Monitor.IsEntered(box), 1) + Bit(Box.StaticHeld(), 2) +
                        Bit(Generic<int>.Held(), 3);
                    try { box.Throws(input); } catch (InvalidOperationException) { result += Bit(!Monitor.IsEntered(box), 4); }
                    foreach (var held in box.Items()) result += Bit(!held, 5);
                    result += Bit(Box.Countdown(input) <= 0 && !Monitor.IsEntered(typeof(Box)), 6);
                    return result;
                }
            }
            """, true),
        // The only observer: a synchronized method exits its own monitor, so its return's exit throws.
        ["synchronized exits itself"] = ("""
            using System.Runtime.CompilerServices;
            using System.Threading;
            public sealed class Gate
            {
                [MethodImpl(MethodImplOptions.Synchronized)]
                public int ExitsInside(int value)
                {
                    Monitor.Exit(this);
                    return value + 1;
                }
            }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var gate = new Gate();
                    try { return gate.ExitsInside(input); }
                    catch (SynchronizationLockException) { return input + 1000; }
                }
            }
            """, true),
        ["is entered"] = ("""
            using System.Threading;
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var gate = new object();
                    var result = 0;
                    lock (gate) { if (Monitor.IsEntered(gate)) result += 1; }
                    if (!Monitor.IsEntered(gate)) result += 10;
                    return input + result;
                }
            }
            """, true),
    };

    public static TheoryData<string, FinalWasmOptimization> Cases
    {
        get
        {
            var cases = new TheoryData<string, FinalWasmOptimization>();
            foreach (var name in Programs.Keys)
            {
                cases.Add(name, FinalWasmOptimization.O0);
                cases.Add(name, FinalWasmOptimization.O3);
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnswersAsDesktopDoesAndRecordsEntriesOnlyWhereTheyCanBeObserved(string name, FinalWasmOptimization optimization)
    {
        var (source, records) = Programs[name];
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("MonitorOwnership", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        Assert.Equal(records, RecordsEntries(result.Program));
        Assert.Equal(Desktop(source, 41), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41,
            WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // C# without optimization lowers a lock statement the same way, so its exits are held too.
    [Fact]
    public void ADebugBuildsLocksFoldToo()
    {
        var (source, _) = Programs["paired"];
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("MonitorOwnershipDebug", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32));

        Assert.False(RecordsEntries(result.Program));
        Assert.Equal(Desktop(source, 41), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41,
            WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // .NET does not load a value type with a synchronized method, so reaching one fails the build.
    [Fact]
    public void ASynchronizedMethodOfAValueTypeFailsTheBuild()
    {
        const string source = """
            using System.Runtime.CompilerServices;
            public struct Counter
            {
                public int Value;
                [MethodImpl(MethodImplOptions.Synchronized)]
                public int Next() => ++Value;
            }
            public static class EntryPoint
            {
                public static int Run(int input) => new Counter { Value = input }.Next();
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("MonitorOwnershipValueType", source);

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32)));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, error.Diagnostic.Code);
        Assert.Contains("Synchronized Method in Value Type.", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    // The list of entered objects is built from Monitor's LockState, which only recording allocates.
    private static bool RecordsEntries(ReachableProgram program) =>
        program.Methods.Values.Any(body => body.Method.DeclaringType.ToString()
            .Contains("System.Threading.Monitor", StringComparison.Ordinal) &&
            body.Method.DeclaringType.ToString().Contains("LockState", StringComparison.Ordinal));

    private static int Desktop(string source, int input)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("MonitorOwnership.Desktop",
            [CSharpSyntaxTree.ParseText(source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext("MonitorOwnership.Desktop", isCollectible: true);
        try
        {
            return (int)context.LoadFromStream(stream).GetType("EntryPoint")!.GetMethod("Run")!.Invoke(null, [input])!;
        }
        finally
        {
            context.Unload();
        }
    }
}
