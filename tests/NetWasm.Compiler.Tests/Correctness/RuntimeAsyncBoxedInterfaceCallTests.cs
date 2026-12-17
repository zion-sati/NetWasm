// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A runtime-async method that boxes a struct and calls an interface member on the box, beside an await: the call
// becomes a constrained call on a copy of the value (BoxedReceiverCallRewriter), and the method's suspension return
// stays one through that rewrite. Minimal is the smallest such method; Closer is the shape of System.Text.Json's union
// classifier test without TUnit (a closure, a generic awaited read, a try/catch helper and a custom awaiter);
// CallAfterAwait moves the call past the await. EnumEquals is the same through EnumEqualsCallRewriter, which compares
// an enum's value with a boxed one's in place of its Equals call. At None, O0 and O1 the method's own body holds the
// lowering's catch, so every suspension leaves a protected block; from O2 on the body is separate and its entry holds
// the catch, so InTry and EnumEqualsInTry put the call and the await in a try of the method's own. BoxOnly (the box
// without the interface call) and Helper (the call in a synchronous helper) are controls. Each runs from Debug and
// Release IL on wasm32 and wasm64 at every optimization level, against desktop .NET.
public sealed class RuntimeAsyncBoxedInterfaceCallTests(CorrectnessTestRunner runner)
{
    private const string Namespace = "NetWasm.Correctness.RuntimeAsyncBoxedInterfaceCall";

    private sealed record Shape(string Name, string Declarations, string Body);

    private const string Boxed = """
        public interface IBoxed { object? Value { get; } }

        public struct S : IBoxed
        {
            public object? V;
            public object? Value => V;
        }

        public static class Sink
        {
            public static int Hash;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Take(object? value) => Hash = Hash * 31 + EntryPoint.Hash(value?.ToString() ?? "null");
        }
        """;

    private static readonly Shape[] Cases =
    [
        new("Minimal", Boxed + """

            public static class Work
            {
                public static async Task Run(string text)
                {
                    S result = new S { V = text };
                    Sink.Take(((IBoxed)result).Value);
                    await Task.CompletedTask;
                }
            }
            """, """
            EntryPoint.Drive(Work.Run("x" + input));
            return Sink.Hash;
            """),
        new("CallAfterAwait", Boxed + """

            public static class Work
            {
                public static async Task Run(string text)
                {
                    S result = new S { V = text };
                    await new Later();
                    Sink.Take(((IBoxed)result).Value);
                }
            }
            """, """
            EntryPoint.Drive(Work.Run("x" + input));
            return Sink.Hash;
            """),
        new("Closer", Boxed + """

            public sealed class Options { public int N; }

            public sealed class Boom : Exception { }

            public sealed class Check
            {
                private readonly object? _value;
                public Check(object? value) => _value = value;
                public Check IsEqualTo(object? other)
                {
                    Sink.Take(Equals(_value, other));
                    return this;
                }
                public TaskAwaiter<object?> GetAwaiter() => Task.FromResult(_value).GetAwaiter();
            }

            public sealed class Work
            {
                private static Options Configure(Action<int> modifier)
                {
                    modifier(1);
                    return new Options();
                }

                private static async Task<T> Read<T>(string json, Options options, bool streaming) where T : new()
                {
                    await new Later();
                    return new T();
                }

                private static async Task<Boom?> Throws<T>(Func<Task<T>> action)
                {
                    try
                    {
                        await action();
                        return null;
                    }
                    catch (Boom e)
                    {
                        return e;
                    }
                }

                public async Task Exact(bool addCase)
                {
                    var options = Configure(n =>
                    {
                        if (addCase)
                        {
                            n++;
                        }
                    });

                    if (addCase)
                    {
                        S result = await Read<S>("{}", options, streaming: true);
                        await new Check(((IBoxed)result).Value).IsEqualTo("custom");
                    }
                    else
                    {
                        await new Check(await Throws(() => Read<S>("{}", options, streaming: true)));
                    }
                }
            }
            """, """
            var work = new Work();
            EntryPoint.Drive(work.Exact(true));
            EntryPoint.Drive(work.Exact(input == 0));
            return Sink.Hash;
            """),
        new("EnumEquals", """
            public enum Color { Red, Green }

            public static class Work
            {
                public static async Task<int> Run(Color first, Color second)
                {
                    var same = first.Equals(second);
                    await new Later();
                    return same ? 3 : 5;
                }
            }
            """, """
            return EntryPoint.Drive(Work.Run(Color.Red, input == 0 ? Color.Red : Color.Green));
            """),
        new("InTry", Boxed + """

            public static class Work
            {
                public static async Task Run(string text)
                {
                    try
                    {
                        S result = new S { V = text };
                        Sink.Take(((IBoxed)result).Value);
                        await new Later();
                        if (text.Length > 5) throw new InvalidOperationException();
                    }
                    catch (InvalidOperationException)
                    {
                        Sink.Take("caught");
                    }
                }
            }
            """, """
            EntryPoint.Drive(Work.Run("x" + input));
            EntryPoint.Drive(Work.Run("longer" + input));
            return Sink.Hash;
            """),
        new("EnumEqualsInTry", """
            public enum Color { Red, Green }

            public static class Work
            {
                public static async Task<int> Run(Color first, Color second)
                {
                    try
                    {
                        var same = first.Equals(second);
                        await new Later();
                        return same ? 3 : 5;
                    }
                    catch (InvalidOperationException)
                    {
                        return 7;
                    }
                }
            }
            """, """
            return EntryPoint.Drive(Work.Run(Color.Red, input == 0 ? Color.Red : Color.Green));
            """),
        new("BoxOnly", Boxed + """

            public static class Work
            {
                public static async Task Run(string text)
                {
                    S result = new S { V = text };
                    object boxed = result;
                    Sink.Take(boxed is S unboxed ? unboxed.V : null);
                    await Task.CompletedTask;
                }
            }
            """, """
            EntryPoint.Drive(Work.Run("x" + input));
            return Sink.Hash;
            """),
        new("Helper", Boxed + """

            public static class Work
            {
                private static object? ValueOf(IBoxed boxed) => boxed.Value;

                public static async Task Run(string text)
                {
                    S result = new S { V = text };
                    Sink.Take(ValueOf(result));
                    await Task.CompletedTask;
                }
            }
            """, """
            EntryPoint.Drive(Work.Run("x" + input));
            return Sink.Hash;
            """),
    ];

    private static readonly string[] MatrixCells =
    [
        "Debug-Wasm32-Direct-Linked",
        "Release-Wasm32-Direct-Linked",
        "Debug-Wasm64-Direct-Linked",
        "Release-Wasm64-Direct-Linked",
    ];

    public static TheoryData<string, string, FinalWasmOptimization> Cells
    {
        get
        {
            var cells = new TheoryData<string, string, FinalWasmOptimization>();
            foreach (var shape in Cases)
            {
                foreach (var cell in MatrixCells)
                {
                    foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None,
                        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Oz,
                        FinalWasmOptimization.O3])
                    {
                        cells.Add(shape.Name, cell, optimization);
                    }
                }
            }
            return cells;
        }
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void CallsMatchDesktop(string name, string cell, FinalWasmOptimization optimization)
    {
        var shape = Cases.Single(candidate => candidate.Name == name);
        runner.Run(new CorpusFixture("BoxedInterfaceCall" + name, Namespace, Program(shape), [0, 1])
        {
            CaseId = "runtime-async.boxed-interface-call",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare a runtime-async method's boxed interface call with desktop .NET's.",
            Optimization = optimization,
            // A Debug build records stack traces with lines, as the SDK's Debug configuration does.
            EmitStackTrace = cell.StartsWith("Debug", StringComparison.Ordinal),
        });
    }

    private static string Program(Shape shape) => $$"""
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace {{Namespace}};

        {{shape.Declarations}}

        // Suspends every time: the continuation waits in EntryPoint's queue, which Drive runs, the same on desktop and on
        // NetWasm, with no thread pool and no event loop.
        public readonly struct Later : INotifyCompletion
        {
            public Later GetAwaiter() => this;
            public bool IsCompleted => false;
            public void GetResult() { }
            public void OnCompleted(Action continuation) => EntryPoint.Pending.Enqueue(continuation);
        }

        public static class EntryPoint
        {
            internal static readonly Queue<Action> Pending = new();

            public static int Trace() => 0;

            public static void Drive(Task task)
            {
                while (!task.IsCompleted && Pending.Count != 0) Pending.Dequeue()();
                task.GetAwaiter().GetResult();
            }

            public static T Drive<T>(Task<T> task)
            {
                Drive((Task)task);
                return task.Result;
            }

            public static int Run(int input)
            {
                {{shape.Body}}
            }

            public static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }
        }
        """;
}
