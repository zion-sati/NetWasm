// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

// The checked mode's memory layer: each access managed code makes is checked against what is live in the runtime. A sound
// program gives desktop's results with it. A program that leaves an object, a frame or a freed object stops there, whatever
// let it: these do it with unsafe code outside its contract, which is what a check the optimizer wrongly removed amounts to.
public sealed class CheckedMemoryTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization, string> Sound => new()
    {
        { FinalWasmOptimization.O0, "Release-Wasm32-Direct-Linked" },
        { FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked" },
        { FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked" },
        { FinalWasmOptimization.Oz, "Release-Wasm32-Optimized-Linked" },
    };

    [Theory]
    [MemberData(nameof(Sound))]
    public void ASoundProgramGivesDesktopsResults(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new($"CheckedMemorySound{optimization}", "CheckedMemorySound", SoundSource, [0, 1, 7, 40])
        {
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            ChecksMemory = true,
            AllowUnsafe = true,
            Optimization = optimization,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private static readonly string[] Victims =
    [
        "PastArray", "PastString", "PastObject", "PastArrayVector", "PastArrayCopy", "PastArrayFill", "FreedArray", "LeftFrame",
        "PastFrame", "SumPastSpan", "WritePastSpan", "ScalePastSpan", "SearchPastSpan",
    ];

    // What the runtime says each time, in the order of the victims.
    private static readonly string[] Reports =
    [
        PastEnd, PastEnd, PastEnd, PastEnd, PastEnd, PastEnd, "collected memory that is no object", LeftFrames, LeftFrames,
        PastEnd, PastEnd, PastEnd, PastEnd,
    ];

    private const string PastEnd = "memory past an object's end";
    private const string LeftFrames = "memory outside the live frames";

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AnAccessOutsideLiveMemoryStopsTheProgram(WasmTarget target, FinalWasmOptimization optimization)
    {
        var inputs = Enumerable.Range(0, Victims.Length).ToImmutableArray();
        var fixture = new CorpusFixture($"CheckedMemoryVictims{optimization}", "CheckedMemoryVictims", VictimSource, inputs)
        {
            AllowUnsafe = true,
            CollectsAtEveryAllocation = true,
            Optimization = optimization,
        };

        var without = Run(fixture, target);
        var with = Run(fixture with { ChecksMemory = true }, target);

        // Over the same runtime each program goes on without the mode, so it is the check that stops it.
        Assert.All(inputs, input => Assert.Equal((Victims[input], OracleObservationKind.Value), (Victims[input], without[input].Kind)));
        Assert.All(inputs, input => Assert.Equal((Victims[input], OracleObservationKind.Trap), (Victims[input], with[input].Kind)));
        // The run's standard error holds every report.
        var reports = Regex.Matches(with[0].Detail!, "NetWasm: managed code accessed ([^:]*):").Select(static match => match.Groups[1].Value);
        Assert.Equal(Reports, reports);
    }

    // A span's bounds check is a branch, and the pass that settles branches by their ranges leaves no record of one it
    // removes. With that decision wrong the module holds nothing to verify, and the access itself is what stops.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AWronglyRemovedSpanCheckStopsAtItsAccess(WasmTarget target, FinalWasmOptimization optimization)
    {
        var fixture = new CorpusFixture($"CheckedMemoryMutant{optimization}", "CheckedMemoryMutant", MutantSource, [2, 3])
        {
            Optimization = optimization,
            ChecksMemory = true,
        };

        var sound = Run(fixture, target);
        var mutant = Run(fixture, target, RemovedSpanChecks.Compiler);

        Assert.Equal((OracleObservationKind.Value, 30), (sound[2].Kind, sound[2].Value));
        Assert.Equal((OracleObservationKind.ManagedException, "System.IndexOutOfRangeException"), (sound[3].Kind, sound[3].ExceptionType));
        Assert.Equal((OracleObservationKind.Value, 30), (mutant[2].Kind, mutant[2].Value));
        Assert.Equal(OracleObservationKind.Trap, mutant[3].Kind);
        Assert.Contains($"NetWasm: managed code accessed {PastEnd}:", mutant[3].Detail, StringComparison.Ordinal);
    }

    // A loop's copy leaves out the element checks its test ahead of the loop settles, and an address that follows the
    // counter has no check at all. The proof layer stops the first mistake at its access and the memory layer the second.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AWrongLoopRewriteStopsAtItsAccess(WasmTarget target, FinalWasmOptimization optimization)
    {
        var range = new CorpusFixture($"CheckedMemoryRange{optimization}", "CheckedMemoryRange", RangeSource, [3, 4])
        {
            Optimization = optimization,
            ChecksMemory = true,
        };
        var step = new CorpusFixture($"CheckedMemoryStep{optimization}", "CheckedMemoryStep", StepSource, [1, 8])
        {
            AllowUnsafe = true,
            Optimization = optimization,
            ChecksMemory = true,
        };

        var soundRange = Run(range, target);
        var soundStep = Run(step, target);
        var mutantRange = Run(range, target, LoopMutants.UntestedRange);
        var mutantStep = Run(step, target, LoopMutants.DoubledStep);

        var hash = ((17 * 31 + 10) * 31 + 20) * 31 + 30;
        Assert.Equal((OracleObservationKind.Value, hash), (soundRange[3].Kind, soundRange[3].Value));
        Assert.Equal((OracleObservationKind.ManagedException, "System.IndexOutOfRangeException"), (soundRange[4].Kind, soundRange[4].ExceptionType));
        Assert.Equal((OracleObservationKind.Value, hash), (mutantRange[3].Kind, mutantRange[3].Value));
        Assert.Equal(OracleObservationKind.Trap, mutantRange[4].Kind);
        // The proof layer stops without a report, which the memory layer would have written; without the mode the read goes on.
        Assert.Null(mutantRange[4].Detail);
        Assert.Equal(OracleObservationKind.Value, Run(range with { ChecksMemory = false }, target, LoopMutants.UntestedRange)[4].Kind);

        Assert.Equal((OracleObservationKind.Value, 1), (soundStep[1].Kind, soundStep[1].Value));
        Assert.Equal((OracleObservationKind.Value, Enumerable.Range(1, 8).Aggregate(static (total, value) => total * 3 + value)),
            (soundStep[8].Kind, soundStep[8].Value));
        Assert.Equal((OracleObservationKind.Value, 1), (mutantStep[1].Kind, mutantStep[1].Value));
        Assert.Equal(OracleObservationKind.Trap, mutantStep[8].Kind);
        Assert.Contains($"NetWasm: managed code accessed {PastEnd}:", mutantStep[8].Detail, StringComparison.Ordinal);
    }

    private const string RangeSource = """
        using System.Runtime.CompilerServices;
        namespace CheckedMemoryRange;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Victim(int[] values, int count)
            {
                var hash = 17;
                for (var i = 0; i < count; i++) hash = hash * 31 + values[i];
                return hash;
            }

            public static int Run(int input) => Victim(new int[] { 10, 20, 30 }, input);
        }
        """;

    private const string StepSource = """
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        namespace CheckedMemoryStep;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Victim(int[] values)
            {
                ref var start = ref MemoryMarshal.GetArrayDataReference(values);
                var total = 0;
                for (var i = 0; i < values.Length; i++) total = total * 3 + Unsafe.Add(ref start, i);
                return total;
            }

            public static int Run(int input)
            {
                var values = new int[input];
                for (var i = 0; i < values.Length; i++) values[i] = i + 1;
                return Victim(values);
            }
        }
        """;

    private const string MutantSource = """
        using System;
        using System.Runtime.CompilerServices;
        namespace CheckedMemoryMutant;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Victim(ReadOnlySpan<int> values, int index) => values[index];

            public static int Run(int input)
            {
                var values = new int[3];
                for (var i = 0; i < values.Length; i++) values[i] = 10 * (i + 1);
                return Victim(values, input);
            }
        }
        """;

    private static ImmutableDictionary<int, OracleObservation> Run(
        CorpusFixture fixture, WasmTarget target, ICorpusApplicationCompiler? compiler = null)
    {
        var harness = new ServiceCollection().AddCompilerCorrectnessHarness();
        // A sweep that checks or stresses every fixture leaves this comparison as it is.
        var tools = (LinkedCorpusToolEnvironment)harness.Last(static service => service.ServiceType == typeof(LinkedCorpusToolEnvironment))
            .ImplementationInstance!;
        harness.AddSingleton(tools with { Collector = null, GcStress = null, CheckMemory = null });
        if (compiler is not null) harness.AddSingleton(compiler);
        using var services = harness.BuildServiceProvider();
        var root = services.GetRequiredService<ICorpusRunDirectoryFactory>().Create();
        var compilation = services.GetRequiredService<IRoslynCorpusCompiler>().Compile(fixture, CilProfile.Release, Path.Combine(root, "Release"));
        var execution = services.GetRequiredService<ILinkedCorpusOracleRunner>().CompileBuildAndRun(
            compilation, new(CilProfile.Release, target, CorpusWasmForm.Direct, CorpusExecutionBackend.Linked));
        services.GetRequiredService<ICorpusRunDirectoryCleaner>().Clean(root);
        return execution.Observations;
    }

    private const string VictimSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Runtime.Intrinsics;
        namespace CheckedMemoryVictims;

        public sealed class Holder
        {
            public int Value = 5;
        }

        public static unsafe class EntryPoint
        {
            private static int s_kept;

            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastArray(int[] values, int index) => Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(values), index);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastString(string text, int index) => Unsafe.Add(ref MemoryMarshal.GetReference(text.AsSpan()), index);

            // Eight bytes from the end of the field: wasm64 pads the object by four.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastObject(Holder holder, int index) => (int)Unsafe.As<int, long>(ref Unsafe.Add(ref holder.Value, index));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastArrayVector(byte[] values, nuint index) =>
                Vector128.LoadUnsafe(ref MemoryMarshal.GetArrayDataReference(values), index).GetElement(0);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastArrayCopy(byte[] source, byte[] destination, uint length)
            {
                Unsafe.CopyBlockUnaligned(ref destination[0], ref source[0], length);
                return destination[0];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastArrayFill(byte[] values, uint length)
            {
                Unsafe.InitBlockUnaligned(ref values[0], 0, length);
                return values[0];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static nint Address(int[] values) => (nint)Unsafe.AsPointer(ref values[0]);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static nint Unrooted() => Address(new int[] { 1, 2, 3 });

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FreedArray()
            {
                var address = Unrooted();
                GC.Collect();
                return *(int*)address;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static nint Left(int value)
            {
                var block = stackalloc int[16];
                for (var i = 0; i < 16; i++) block[i] = value + i;
                s_kept += block[value & 15];
                return (nint)block;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastFrame(int index)
            {
                var block = stackalloc int[16];
                block[0] = 1;
                return block[index] + block[0];
            }

            // A span one element longer than its array: what the loop passes make of these loops (vectors, unrolled walks,
            // raw addresses behind one test) goes past the end as it would behind a wrong test.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumPastSpan(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++) sum += values[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WritePastSpan(Span<short> values)
            {
                for (var i = 0; i < values.Length; i++) values[i] = 0;
                return values[0];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ScalePastSpan(ReadOnlySpan<float> values, float[] scaled)
            {
                for (var i = 0; i < values.Length; i++) scaled[i] = values[i] * 2f;
                return (int)scaled[0];
            }

            private static int Case(int input) => input switch
            {
                0 => PastArray(new int[3], 3),
                1 => PastString(new string('a', 5), 6),
                2 => PastObject(new Holder(), 1),
                3 => PastArrayVector(new byte[32], 17),
                4 => PastArrayCopy(new byte[64], new byte[33], 34),
                5 => PastArrayFill(new byte[33], 34),
                6 => FreedArray(),
                7 => *(int*)Left(input),
                8 => PastFrame(200),
                9 => SumPastSpan(MemoryMarshal.CreateReadOnlySpan(ref (new int[33])[0], 34)),
                10 => WritePastSpan(MemoryMarshal.CreateSpan(ref (new short[36])[0], 37)),
                11 => ScalePastSpan(MemoryMarshal.CreateReadOnlySpan(ref (new float[33])[0], 34), new float[64]),
                _ => MemoryMarshal.CreateReadOnlySpan(ref (new byte[40])[0], 41).IndexOf((byte)7),
            };

            // Only whether it returns counts: what lies outside is whatever it is.
            public static int Run(int input) => Case(input) == int.MinValue ? 1 : 0;
        }
        """;

    private const string SoundSource = """
        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Text;
        using System.Threading.Tasks;
        namespace CheckedMemorySound;

        public struct Pair
        {
            public string First;
            public int Second;
            public object? Third;
        }

        [InlineArray(5)]
        public struct Five
        {
            private int _first;
        }

        public abstract class Shape
        {
            public abstract int Area();
        }

        public sealed class Box(int side) : Shape
        {
            public override int Area() => side * side;
        }

        public sealed class Line : Shape
        {
            public override int Area() => 0;
        }

        public static class EntryPoint
        {
            private static readonly int[] Table = [3, 1, 4, 1, 5, 9, 2, 6];

            public static int Trace() => 0;

            private static int Arrays(int input)
            {
                var values = new int[input + 9];
                for (var i = 0; i < values.Length; i++) values[i] = i * input ^ Table[i & 7];
                var copy = new int[values.Length + 3];
                Array.Copy(values, 0, copy, 2, values.Length);
                Array.Sort(copy);
                var grid = new int[3, 4];
                for (var row = 0; row < 3; row++)
                    for (var column = 0; column < 4; column++) grid[row, column] = copy[row + column];
                return copy[^1] + grid[2, 3] + values.Sum() + Array.IndexOf(copy, values[3]);
            }

            private static int Spans(int input)
            {
                Span<byte> block = stackalloc byte[100];
                block.Fill((byte)input);
                block.Slice(3, 40).Clear();
                Span<byte> tail = block[60..];
                tail[^1] = 9;
                var bytes = block.ToArray();
                var sum = 0;
                foreach (var value in bytes) sum = sum * 3 + value;
                return sum + bytes.AsSpan().IndexOf((byte)9) + (block.SequenceEqual(bytes) ? 1 : 0);
            }

            private static int Strings(int input)
            {
                var builder = new StringBuilder();
                for (var i = 0; i < 40; i++) builder.Append(i * input).Append(i % 5 == 0 ? ", " : ";");
                var text = builder.ToString();
                var parts = text.Split(',');
                var encoded = Encoding.UTF8.GetBytes(text + "\u00e9\u20ac");
                var round = Encoding.UTF8.GetString(encoded);
                return parts.Length + round.Length + text.IndexOf(';', 20) + text.LastIndexOf("; ", StringComparison.Ordinal) +
                    string.Concat(parts).Replace(";", "", StringComparison.Ordinal).Length +
                    int.Parse((input * 1234567).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) +
                    text.ToUpperInvariant().GetHashCode(StringComparison.Ordinal) % 1;
            }

            private static int Structs(int input)
            {
                var pairs = new Pair[6];
                for (var i = 0; i < pairs.Length; i++) pairs[i] = new Pair { First = new string('x', i), Second = i * input, Third = i };
                ref var fourth = ref pairs[4];
                fourth.Third = "third";
                var five = default(Five);
                for (var i = 0; i < 5; i++) five[i] = i + input;
                var total = 0;
                foreach (var value in five) total += value;
                return total + fourth.First.Length + fourth.Second + ((string)pairs[4].Third!).Length + (int)pairs[5].Third!;
            }

            private static int Collections(int input)
            {
                var map = new Dictionary<string, List<int>>();
                for (var i = 0; i < 60; i++)
                {
                    var key = "k" + i % 7;
                    if (!map.TryGetValue(key, out var list)) map[key] = list = [];
                    list.Add(i * input);
                }
                Shape[] shapes = [new Box(3), new Line(), new Box(input)];
                return map.OrderBy(static pair => pair.Key, StringComparer.Ordinal).Select(static pair => pair.Value.Count * pair.Value[^1]).Sum() +
                    shapes.Sum(static shape => shape.Area());
            }

            private static int Exceptions(int input)
            {
                var result = 0;
                for (var i = 0; i < 6; i++)
                {
                    try
                    {
                        result += Table[i + input % 5 + 2] / (i % 3);
                    }
                    catch (DivideByZeroException)
                    {
                        result += 10;
                    }
                    catch (IndexOutOfRangeException error) when (error.Message.Length > input % 2)
                    {
                        result += 100;
                    }
                    finally
                    {
                        result++;
                    }
                }
                return result;
            }

            private static async Task<int> Later(int input)
            {
                var values = new int[4];
                for (var i = 0; i < values.Length; i++) values[i] = await Task.FromResult(i + input);
                return values.Sum();
            }

            public static int Run(int input) => HashCode(
                Arrays(input), Spans(input), Strings(input), Structs(input), Collections(input), Exceptions(input), Later(input).Result);

            private static int HashCode(params ReadOnlySpan<int> values)
            {
                var hash = 17;
                foreach (var value in values) hash = hash * 31 + value;
                return hash;
            }
        }
        """;
}
