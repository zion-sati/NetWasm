// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An SDK build leaves the state machine of an async method to the compiler (runtime-async). One that an edit adds, and what it
// awaits, comes from the last compile like any other added method.
public sealed class HotReloadAddedAsyncMethodTests(HotReloadProgramRunner programs)
{
    private const string Added = """
        static async Task<int> Loaded(int value) { await Paused(); return value + 1; }
        static async Task<string> Named(int value) { var first = await Loaded(value); await Task.CompletedTask; return "n" + (first + value); }
        static async ValueTask<Wide> Wide(int value) { var wide = new Wide { One = value, Text = await Named(value) }; await Paused(); return wide; }
        static async Task<int> Taken(int value) { var wide = await Wide(value); return wide.One * 10 + wide.Text.Length; }
        public struct Fresh { public int At; public string Text; }
        static async Task<Fresh> Made(int value) { await Paused(); return new Fresh { At = value, Text = "made" }; }
        static async Task<int> Renewed(int value) { var fresh = await Made(value); return fresh.At * 10 + fresh.Text.Length; }
        static async Task Caught() { try { await Paused(); throw new InvalidOperationException("thrown"); } catch (InvalidOperationException error) { await Paused(); s_seen = error.Message.Length; } finally { await Known(0); s_seen++; } }
        static async Task<int> Counted() { await Caught(); return s_seen; }
        static async Task<T> Same<T>(T value) { await Paused(); return value; }
        static async Task<int> Every(IEnumerable<int> items) { var sum = 0; foreach (var item in items) sum += await Loaded(item); return sum; }
        static async IAsyncEnumerable<int> Numbers(int last) { for (var next = 0; next < last; next++) { await Paused(); yield return next; } }
        static async Task<int> Summed(int last) { var sum = 0; await foreach (var next in Numbers(last)) sum += next; return sum; }
        """;

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddedAsyncMethods", "runtime-async=on");

    [Theory]
    [InlineData("Ended(Loaded(value))", "last, last")]
    [InlineData("Ended(Named(value)).Length", "last, last")]
    [InlineData("Ended(Same(value)) + Ended(Every(new[] { value, 2 }))", "last, last")]
    [InlineData("Ended(Same(\"text\")).Length", "last, last")]
    // Of a struct that comes with the edit.
    [InlineData("Ended(Renewed(value))", "last, last")]
    // Whole: the first ValueTask<Wide> asks an IValueTaskSource<Wide> for the result, and no code of the program calls one.
    [InlineData("Ended(Taken(value))", "whole, last")]
    [InlineData("Ended(Wide(value).AsTask()).Text.Length", "whole, last")]
    [InlineData("Ended(Started(async () => { await Paused(); return value + 5; }))", "last, last")]
    [InlineData("Ended(Summed(4))", "last, last")]
    [InlineData("Ended(Counted())", "last, last")]
    public void AnEditCallsAnAsyncMethodThatItAdds(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Source("", "Ended(Known(value))"), Source(Added, asked), Source(Added, $"100 + {asked}"));
        }
    }

    // A method and what awaits it name it by the same address, whichever edit each comes from.
    [Fact]
    public void ALaterEditOfOneOfTwoAddedMethodsStillAwaitsTheOther()
    {
        const string Asked = "Ended(Named(value)).Length";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, "one of two", "last, last, last", Source("", "Ended(Known(value))"), Source(Added, Asked),
                Source(Added.Replace("return \"n\" +", "return \"caller\" +"), Asked), Source(Added.Replace("return value + 1;", "return value + 1000;"), Asked));
        }
    }

    private static string Source(string added, string asked) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        public struct Seen { public int Side; }
        public struct Wide { public int One; public string Text; }
        public static class EntryPoint
        {
            static int s_seen;
            static TaskCompletionSource<int> s_gate = new();
            {{added}}
            static async Task<int> Known(int value) { try { await Paused(); } catch (InvalidOperationException) { return 1; } return await Ready(value) ? value : 0; }
            static async Task<bool> Ready(int value) { await Paused(); return value != 77; }
            static async Task<int> Gone() { await ((Task)Paused()).ContinueWith(static task => { }); return 1; }
            static async Task<string> Words(int value) { await Paused(); return "words" + value; }
            static Task<int> Paused() => s_gate.Task;
            static Task<int> Started(Func<Task<int>> work) => work();
            static T Ended<T>(Task<T> task)
            {
                while (!task.IsCompleted) { var gate = s_gate; s_gate = new(); gate.SetResult(1); }
                return task.Result;
            }
            static async Task<int> Counting() { await Paused(); return s_seen; }
            // Objects of structs are compared, so the program's calls have the comparison in place. A result that waits is boxed.
            static bool Alike(object one, object other) => one.Equals(other);
            static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + (Alike(new Seen { Side = value }, new Seen { Side = value }) ? 0 : 1000) + (Alike(new Wide(), new Wide()) ? 0 : 1000) + (s_seen == 99 ? Ended(Gone()) + Ended(Words(value)).Length + Ended(Counting()) + Ended(Started(() => Known(1))) + new Wide { One = 1 }.One : 0);
        }
        """;
}
