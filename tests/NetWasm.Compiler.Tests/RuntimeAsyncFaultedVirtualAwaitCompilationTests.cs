// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An await of a virtual call that suspended on the task of an override that is not lowered, and resumed with that task
// faulted, rethrows its exception where the await is. The method must then go on as a call that is not being resumed:
// a later protected block it enters, or a loop it reaches, must not dispatch to an await inside it as if resuming there.
// Upstream's JIT has no such state (a resumption's continuation is consumed as it resumes). Each program catches the
// exception, then awaits Task.Delay inside a try of its own, three times; desktop .NET 11 prints the expected output.
public sealed class RuntimeAsyncFaultedVirtualAwaitCompilationTests
{
    // Op's overrides in Plain are not async methods: each returns the task of a lowered method that suspends, then
    // throws. Lowered's are async methods, so an await of Op's calls keeps its request that a lowered override take the
    // call directly; Main takes Op from a callee that suspended, so which override runs is not known where it awaits.
    private const string Calls = """
        using System;
        using System.Threading.Tasks;

        public abstract class Op
        {
            public abstract Task Void();
            public abstract Task<int> Value();
            public abstract ValueTask VoidValue();
            public abstract ValueTask<int> ValueValue();
        }

        public sealed class Plain : Op
        {
            public override Task Void() => Program.Fail();
            public override Task<int> Value() => Program.FailWith();
            public override ValueTask VoidValue() => new(Program.Fail());
            public override ValueTask<int> ValueValue() => new(Program.FailWith());
        }

        public sealed class Lowered : Op
        {
            public override async Task Void() => await Task.Yield();
            public override async Task<int> Value() { await Task.Yield(); return 1; }
            public override async ValueTask VoidValue() => await Task.Yield();
            public override async ValueTask<int> ValueValue() { await Task.Yield(); return 1; }
        }

        public static class Program
        {
            internal static async Task Fail()
            {
                await Task.Delay(1);
                throw new InvalidOperationException("failed");
            }

            internal static async Task<int> FailWith()
            {
                await Task.Delay(1);
                throw new InvalidOperationException("failed");
            }

            private static async Task<Op> Pick(bool lowered)
            {
                await Task.Delay(1);
                return lowered ? new Lowered() : new Plain();
            }

            public static async Task<int> Main()
            {
                var op = await Pick(Environment.GetEnvironmentVariable("NETWASM_LOWERED") == "1");
                var failed = 0;
                for (var round = 0; round < 3; round++)
                {
                    try
                    {
                        /*CALL*/await op.Void()/*END*/;
                        Console.WriteLine("round " + round + ": not failed");
                    }
                    catch (InvalidOperationException)
                    {
                        failed++;
                    }

                    try
                    {
                        await Task.Delay(1);
                        Console.WriteLine("round " + round + ": awaited after the failed call");
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("round " + round + ": " + e.Message);
                        return 1;
                    }
                }

                Console.WriteLine("failed calls: " + failed);
                return 0;
            }
        }
        """;

    // HttpClient's response body read, where this was found: a stream whose ReadAsync is not async wraps one whose
    // read a CancellationTokenSource's timer cancels, completing a TaskCompletionSource inline; a callee that suspended
    // hands the wrapper back. Main catches the cancellation, disposes the stream, then awaits Task.Delay. When the
    // wrapper's construction is where Main awaits it, the compiler knows the receiver's type and the await keeps no
    // request: that read passes without the fix, so this one doesn't build the wrapper there.
    private const string CancelledRead = """
        using System;
        using System.IO;
        using System.Threading;
        using System.Threading.Tasks;

        public static class Program
        {
            private abstract class ReadOnly : Stream
            {
                public override bool CanRead => true;
                public override bool CanSeek => false;
                public override bool CanWrite => false;
                public override long Length => throw new NotSupportedException();
                public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
                public override void Flush() { }
                public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
                public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
                public override void SetLength(long value) => throw new NotSupportedException();
                public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            }

            private sealed class Pending : ReadOnly
            {
                public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
                {
                    var pending = new TaskCompletionSource<int>();
                    using (token.UnsafeRegister(static state => ((TaskCompletionSource<int>)state!).TrySetResult(-1), pending))
                    {
                        if (await pending.Task.ConfigureAwait(false) < 0) throw new OperationCanceledException(token);
                    }

                    return 0;
                }
            }

            private sealed class Wrapper(Stream body) : ReadOnly
            {
                public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
                {
                    var read = body.ReadAsync(buffer, token);
                    return read.IsCompletedSuccessfully ? read : ReadPendingAsync(read);
                }

                private static async ValueTask<int> ReadPendingAsync(ValueTask<int> read) =>
                    await read.ConfigureAwait(false);
            }

            // Hands back the stream it is given, after a suspension: the read's receiver is then of a type the
            // compiler can't see where Main awaits it, so the await keeps its request for a lowered override.
            private static async Task<Stream> Open(Stream body)
            {
                await Task.Delay(1).ConfigureAwait(false);
                return body;
            }

            public static async Task<int> Main()
            {
                var buffer = new byte[64];
                var cancelled = 0;
                for (var round = 0; round < 3; round++)
                {
                    var stream = await Open(new Wrapper(new Pending()));
                    try
                    {
                        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(10));
                        while (await stream.ReadAsync(buffer, cancellation.Token) != 0)
                        {
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        cancelled++;
                    }

                    stream.Dispose();
                    try
                    {
                        await Task.Delay(1);
                        Console.WriteLine("round " + round + ": awaited after the cancelled read");
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("round " + round + ": " + e.Message);
                        return 1;
                    }
                }

                Console.WriteLine("cancelled reads: " + cancelled);
                return 0;
            }
        }
        """;

    private static string Expected(string ending) =>
        "round 0: awaited after the " + ending + "\n" +
        "round 1: awaited after the " + ending + "\n" +
        "round 2: awaited after the " + ending + "\n";

    private static string Program(string call) => call switch
    {
        "Task" => Calls,
        "Task<int>" => Calls.Replace("/*CALL*/await op.Void()/*END*/", "await op.Value()", StringComparison.Ordinal),
        "ValueTask" => Calls.Replace("/*CALL*/await op.Void()/*END*/", "await op.VoidValue()", StringComparison.Ordinal),
        "ValueTask<int>" => Calls.Replace("/*CALL*/await op.Void()/*END*/", "await op.ValueValue()", StringComparison.Ordinal),
        _ => throw new ArgumentOutOfRangeException(nameof(call)),
    };

    [Theory]
    [InlineData("Task", FinalWasmOptimization.O0)]
    [InlineData("Task<int>", FinalWasmOptimization.O0)]
    [InlineData("ValueTask", FinalWasmOptimization.O0)]
    [InlineData("ValueTask<int>", FinalWasmOptimization.O0)]
    [InlineData("ValueTask<int>", FinalWasmOptimization.O3)]
    [InlineData("Task", FinalWasmOptimization.Oz)]
    public async Task AFaultedOverridesTaskLeavesTheMethodAbleToAwaitAgain(string call, FinalWasmOptimization optimization)
    {
        var output = await Run(Program(call), optimization);
        Assert.Equal(Expected("failed call") + "failed calls: 3\n", output);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    public async Task ACancelledReadThroughAWrappingStreamLeavesTheMethodAbleToAwaitAgain(FinalWasmOptimization optimization)
    {
        var output = await Run(CancelledRead, optimization);
        Assert.Equal(Expected("cancelled read") + "cancelled reads: 3\n", output);
    }

    private static async Task<string> Run(string source, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Asynchronous,
            optimization: optimization, compilerOptimization: optimization);
        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(assets.Root, component);
        var report = $"exit {exitCode}\nstdout:\n{output}\nstderr:\n{error}";
        Assert.True(exitCode == 0, report);
        return output.ReplaceLineEndings("\n");
    }
}
