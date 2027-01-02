// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An exception that leaves a finalizer is unhandled, and .NET ends the process on its finalizer thread: the code that
// waited for the finalizer neither catches it nor goes on. Every expected output here is desktop .NET 11's.
public sealed class EscapingFinalizerCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace ManagedExecutableAsyncMainFixture;

        internal sealed class Finalizable(string name, Action action)
        {
            ~Finalizable()
            {
                Console.WriteLine("begin " + name);
                action();
                Console.WriteLine("end " + name);
            }
        }

        internal static class Program
        {
            private static byte[]? s_sink;
            private static readonly Action Throw = static () => throw new InvalidOperationException("one");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Drop(Action action) => _ = new Finalizable("one", action);

            private static bool Filter(string text)
            {
                Console.WriteLine(text);
                return true;
            }

            private static void Collect()
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            private static void Run(string name)
            {
                switch (name)
                {
                    case "waits":
                        Drop(Throw);
                        try { Collect(); }
                        catch (Exception) when (Filter("filter")) { Console.WriteLine("caught"); }
                        finally { Console.WriteLine("finally"); }
                        break;
                    case "two":
                        Drop(Throw);
                        Drop(Throw);
                        Collect();
                        break;
                    case "allocates":
                        Drop(Throw);
                        for (var i = 0; i < 100000; i++) s_sink = new byte[10000];
                        GC.WaitForPendingFinalizers();
                        break;
                    case "collects first":
                        Drop(static () => { GC.Collect(); Throw(); });
                        Collect();
                        break;
                    case "waits first":
                        Drop(static () => { GC.WaitForPendingFinalizers(); Throw(); });
                        Collect();
                        break;
                    case "waits inside":
                        Drop(static () => Collect());
                        Collect();
                        break;
                    case "catches":
                        Drop(static () =>
                        {
                            try { Throw(); }
                            catch (Exception) when (Filter("inner")) { }
                        });
                        try { Collect(); }
                        catch (Exception) when (Filter("outer")) { }
                        break;
                }
            }

            public static async Task<int> Main(string[] args)
            {
                switch (args[0])
                {
                    case "after an await":
                        await Task.Yield();
                        Drop(Throw);
                        Collect();
                        break;
                    case "event loop":
                        Drop(Throw);
                        GC.Collect();
                        await Task.Delay(50);
                        break;
                    default:
                        Run(args[0]);
                        break;
                }
                Console.WriteLine("after");
                return 0;
            }
        }
        """;

    private static readonly (string Name, string Output)[] Cases =
    [
        ("waits", "begin one\n"),
        ("two", "begin one\n"),
        ("allocates", "begin one\n"),
        ("collects first", "begin one\n"),
        ("waits first", "begin one\n"),
        ("after an await", "begin one\n"),
        ("event loop", "begin one\n"),
        ("waits inside", "begin one\nend one\nafter\n"),
        ("catches", "begin one\ninner\nend one\nafter\n"),
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFinalizersExceptionEndsTheProgram(bool optimize)
    {
        using var assets = TestAssets.Create();
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageCommand(assets, optimize, Source, new(
            ManagedExecutableParameterShape.StringArray,
            ManagedExecutableReturnShape.ExitCode,
            ManagedExecutableCompletionShape.Asynchronous));

        foreach (var (name, expected) in Cases)
        {
            var ends = !expected.EndsWith("after\n", StringComparison.Ordinal);
            var (exitCode, output, error) =
                await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(assets.Root, component, name);

            Assert.True((ends ? 1 : 0) == exitCode, $"{name}: exit code {exitCode}: {output}{error}");
            Assert.Equal((name, expected), (name, output));
            Assert.Equal((name, ends), (name, error.Contains(": one", StringComparison.Ordinal)));
        }
    }
}
