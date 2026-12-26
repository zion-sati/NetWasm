// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// The exception a wrong argument gets from the task and synchronization methods: its type, parameter and message.
public sealed class TaskArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AWrongArgumentIsNamedAndExplained() => runner.Run(new("TaskArgument", "TaskArgument", """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.ExceptionServices;
        using System.Threading;
        using System.Threading.Tasks;

        namespace TaskArgument;

        public static class EntryPoint
        {
            private static readonly Task<int> Pending = new TaskCompletionSource<int>().Task;

            public static int Run(int input) => input switch
            {
                0 => Thrown(static () => Task.WhenAll(new Task[] { null })),
                1 => Thrown(static () => Task.WhenAll(new List<Task> { null })),
                2 => Thrown(static () => Task.WhenAll(new Task<int>[] { null })),
                3 => Thrown(static () => Task.WhenAny(new Task[] { null })),
                4 => Thrown(static () => Task.WhenAny(new Task[0])),
                5 => Thrown(static () => Task.WhenAny(new List<Task>())),
                6 => Thrown(static () => Task.WhenEach(new Task[] { null })),
                7 => Thrown(static () => Task.WhenEach(new Task<int>[] { null })),
                8 => Thrown(static () => new TaskCompletionSource().SetFromTask(Pending)),
                9 => Thrown(static () => new TaskCompletionSource<int>().SetFromTask(Pending)),
                10 => Thrown(static () => new TaskCompletionSource<int>().SetException(new Exception[] { null })),
                11 => Thrown(static () => new TaskCompletionSource<int>().SetException(new Exception[0])),
                12 => Thrown(static () => ExceptionDispatchInfo.Capture(null)),
                13 => Thrown(static () => typeof(int).IsSubclassOf(null)),
                _ => Thrown(static () => new SynchronizationContext().Send(null, null)),
            };

            public static int Trace() => 0;
            public static int TraceCount() => 0;

            private static int Thrown(Action call)
            {
                try { call(); return 0; }
                catch (ArgumentNullException exception) { return 1_000_000 + Text(exception.ParamName) * 1000 + exception.Message.Length; }
                catch (ArgumentException exception) { return 2_000_000 + Text(exception.ParamName) * 1000 + exception.Message.Length; }
                catch (NullReferenceException) { return 3_000_000; }
            }

            private static int Text(string text) => text is null ? 0 : text.Length * 26 + text[0] - 'a';
        }
        """, [.. Enumerable.Range(0, 15)]));
}
