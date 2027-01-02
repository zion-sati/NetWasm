// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// What follows a loop belongs to the code around it, however the loop is left: by a break, a return, a goto, a throw, out
// of a using block, out of nested protected blocks, out of one of several handlers, out of two loops at once or out of an
// awaited loop, and whatever is around it all. Every preset against desktop, with the lists and arrays that take each way.
public sealed class LoopWaysThatNeverMeetCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheCodeAfterTheLoopRunsOnce(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopWaysThatNeverMeetCorpus" + optimization,
            "NetWasm.Correctness.LoopWaysThatNeverMeet",
            $$"""
            {{LoopWaysThatNeverMeet.Usings}}

            namespace NetWasm.Correctness.LoopWaysThatNeverMeet;

            public static class EntryPoint
            {
                {{LoopWaysThatNeverMeet.Members}}

                {{LoopWaysThatNeverMeet.Methods(4)}}

                public static int Run(int input)
                {
                    var lists = new List<int>[]
                    {
                        new(), new() { 5, 3, 8 }, new() { 1, 0, 2 }, new() { 4, 90, 1 }, new() { 6, 2, 3, 0 },
                    };
                    var hash = 17;
                    for (var length = 0; length < 5; length++)
                    {
                        var numbers = new int[length];
                        for (var i = 0; i < length; i++) numbers[i] = i * 3 % 4;
                        foreach (var list in lists)
                        {
                            int result;
                            try
                            {
                                result = input switch
                                {
                                    {{string.Join('\n', LoopWaysThatNeverMeet.Forms.Select(Call))}}
                                    _ => throw new NotSupportedException(),
                                };
                            }
                            catch (FormatException) { result = -9; }
                            catch (InvalidOperationException) { result = -10; }
                            catch (ArgumentException) { result = -11; }
                            hash = unchecked((hash * 31 + result) * 31 + Closed);
                        }
                    }
                    return hash;
                }

                public static int Trace() => 0;
            }
            """,
            [.. Enumerable.Range(0, LoopWaysThatNeverMeet.Forms.Count)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });

    private static string Call(string form, int input)
    {
        var call = $"{form}(list, numbers, Own(length), length)";
        return $"{input} => {(form == "Awaited" ? $"Finish({call})" : call)},";
    }
}
