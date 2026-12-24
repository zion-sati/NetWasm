// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The checked mode's proof layer: each check a proof removed is emitted and traps where it fails. A sound compile gives
// desktop's results with it, exceptions the proofs do not rule out included. A wrong proof of each kind, claimed for a
// method whose check does fail, stops the program inside its catch-all and names the exception and the method.
public sealed class CheckedProofsCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Holder
        {
            public int Value = 5;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NullVictim(Holder holder) => holder.Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexVictim(int[] values, int index) => values[index];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DimensionVictim(int[,] values, int row, int column) => values[row, column];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DivideVictim(int value, int divisor) => value / divisor;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OverflowVictim(int left, int right) => checked(left + right);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Store(object[] values, object value) => values[0] = value;

            // A sealed element type proves the store exact, which an array of another type makes wrong.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreVictim(Holder[] values, Holder value) => values[0] = value;

            // Checks the compiler's own proofs remove.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sound(int[] values, int[,] table, byte left, byte right)
            {
                var sum = checked(left + right);
                for (var i = 0; i < values.Length; i++) sum = sum * 31 + values[i] / 7;
                table[1, 2] = table[1, 2] + sum;
                return sum + table[1, 2];
            }

            // The first access proves the array non-null for the second, whose index can still fail, and the test proves
            // the divisor non-zero, whose division can still overflow: neither exception is ruled out, so a handler in
            // the method or its caller sees it as it does without the proof.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StillFails(int[] values, int index, int dividend, int divisor, int input)
            {
                var result = values[0];
                if (input != 7) return divisor == 0 ? values[index] : dividend / divisor + values[index];
                try
                {
                    result += values[index];
                }
                catch (IndexOutOfRangeException)
                {
                    result += 100;
                }
                if (divisor == 0) return result;
                try
                {
                    result += dividend / divisor;
                }
                catch (OverflowException)
                {
                    result += 1000;
                }
                return result;
            }

            private static int Case(int input, bool fails)
            {
                switch (input)
                {
                    case 0: return NullVictim(fails ? null! : new Holder());
                    case 1: return IndexVictim(new int[3], fails ? 3 : 2);
                    case 2: return DimensionVictim(new int[2, 3], 1, fails ? 3 : 2);
                    case 3: return DivideVictim(9, fails ? 0 : 3);
                    case 4: return OverflowVictim(fails ? int.MaxValue : 1, 1);
                    case 5: Store(fails ? new string[1] : new object[1], new Holder()); return 6;
                    case 7: return StillFails([1, 2], fails ? 2 : 1, fails ? int.MinValue : 6, fails ? -1 : 2, input);
                    case 8: return StillFails([1, 2], fails ? 2 : 1, 0, 0, input);
                    case 9: return StillFails([1, 2], 1, fails ? int.MinValue : 6, fails ? -1 : 2, input);
                    case 10: StoreVictim(fails ? Unsafe.As<Holder[]>(new string[1]) : new Holder[1], new Holder()); return 6;
                    default: return Sound([1, 20, 300], new int[2, 3], (byte)(input * 3), 200);
                }
            }

            public static int Run(int input)
            {
                var result = Case(input, fails: false) * 10;
                try
                {
                    return result + Case(input, fails: true);
                }
                catch (Exception exception)
                {
                    return result + exception switch
                    {
                        NullReferenceException => 1,
                        IndexOutOfRangeException => 2,
                        DivideByZeroException => 3,
                        OverflowException => 4,
                        ArrayTypeMismatchException => 5,
                        _ => 9,
                    };
                }
            }
        }
        """;

    // As desktop .NET computes them: ten times a passing call's result, and the failing call's result or exception.
    private static readonly int[] Expected =
    [
        50 + 1, 2, 2, 30 + 3, 20 + 4, 60 + 5, SoundResult() * 11, 60 + 1101, 20 + 2, 50 + 4,
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void ASoundCompileGivesDesktopsResults(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, target, optimization, ManagedCheckedMode.Proofs, []);

        for (var input = 0; input < Expected.Length; input++)
        {
            Assert.Equal(Expected[input],
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // The checks the proofs remove come back only in the checked mode.
    [Theory]
    [InlineData(ManagedCheckedMode.Disabled)]
    [InlineData(ManagedCheckedMode.Proofs)]
    public void OnlyTheCheckedModeEmitsTheChecksTheProofsRemove(ManagedCheckedMode mode)
    {
        using var assets = TestAssets.Create();
        var printed = Print(assets, Compile(assets, WasmTarget.Wasm32, FinalWasmOptimization.O3, mode, []));

        // StillFails keeps the exception its proofs do not rule out next to the one they do.
        (string Method, string RuledOut)[] removed =
        [
            ("Sound", "NullReference.IndexOutOfRange"), ("Sound", "Overflow"),
            ("StillFails", "NullReference"), ("StillFails", "DivideByZero"),
        ];
        foreach (var (method, ruledOut) in removed)
        {
            Assert.Equal(mode == ManagedCheckedMode.Proofs,
                Function(printed, $"EntryPoint::{method}").Contains($"call $managed.throw.ruledout.{ruledOut}\n", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AWrongProofOfEachKindStopsTheProgramAndNamesItself(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        (int Input, string Victim, string RuledOut)[] victims =
        [
            (0, "NullVictim", "NullReference"), (1, "IndexVictim", "NullReference.IndexOutOfRange"),
            (2, "DimensionVictim", "NullReference.IndexOutOfRange"), (3, "DivideVictim", "DivideByZero"),
            (4, "OverflowVictim", "Overflow"), (10, "StoreVictim", "ArrayTypeMismatch"),
        ];
        var result = Compile(assets, target, optimization, ManagedCheckedMode.Proofs, [.. victims.Select(static victim => victim.Victim)]);

        foreach (var (input, victim, ruledOut) in victims)
        {
            // The store's proof is the compiler's own, and O0 makes none: its check is the ordinary one.
            if (victim == "StoreVictim" && optimization == FinalWasmOptimization.O0)
            {
                Assert.Equal(60 + 5,
                    ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
                continue;
            }
            var error = ExecuteWithStandardWasiNodeExpectingStop(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd);
            Assert.Matches($@"managed\.throw\.ruledout\.{Regex.Escape(ruledOut)}\b[^\n]*\n[^\n]*{victim}", error);
        }
    }

    private static int SoundResult()
    {
        var sum = 18 + 200;
        foreach (var value in new[] { 1, 20, 300 }) sum = sum * 31 + value / 7;
        return sum + sum;
    }

    private static CompilationResult Compile(
        TestAssets assets, WasmTarget target, FinalWasmOptimization optimization, ManagedCheckedMode mode, ImmutableArray<string> victims)
    {
        var assembly = assets.CompileOptimizedSource($"CheckedProofs_{target}_{optimization}_{mode}_{victims.Length}", Source);
        var services = new ServiceCollection().AddNetWasmCompiler();
        if (!victims.IsEmpty)
        {
            var lowerer = services.Last(static service => service.ServiceType == typeof(IWasmMethodLowerer));
            services.AddSingleton(provider => WrongProofs.Around(
                (IWasmMethodLowerer)lowerer.ImplementationFactory!(provider), victims));
        }
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmCompiler>().Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization, EmitTypeNames: true,
            OptimizationOverrides: new WasmOptimizationOverrides(CheckedMode: mode)));
    }

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    private static string Function(string printed, string name)
    {
        var function = Regex.Match(printed,
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }

    // Stands in for an analysis that proves too much: the victims' methods are lowered with every check proven.
    public class WrongProofs : DispatchProxy
    {
        private object _inner = null!;
        private ImmutableArray<string> _victims;

        internal static IWasmMethodLowerer Around(IWasmMethodLowerer inner, ImmutableArray<string> victims)
        {
            var proxy = Create<IWasmMethodLowerer, WrongProofs>();
            ((WrongProofs)(object)proxy)._inner = inner;
            ((WrongProofs)(object)proxy)._victims = victims;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var lowered = targetMethod!.Invoke(_inner, BindingFlags.DoNotWrapExceptions, null, args, null);
            return lowered is StructuredMethod structured && _victims.Contains(structured.Header.Method.Name)
                ? structured with { Header = Proven(structured.Header) }
                : lowered;
        }

        private static StructuredMethodHeader Proven(StructuredMethodHeader header)
        {
            ImmutableHashSet<int> Offsets(params CilOperation[] operations) =>
                [.. header.Instructions.Where(instruction => operations.Contains(instruction.Operation)).Select(static instruction => instruction.Offset)];
            var rectangular = Offsets(CilOperation.LoadRectangularArrayElement);
            return header with
            {
                ArrayBoundsProof = new(header.Instructions, header.Locals, header.LocalSignatureTypes, Offsets(CilOperation.LoadArrayElement))
                {
                    NonNullOffsets = Offsets(CilOperation.LoadField).Union(rectangular),
                    CheckedDimensions = [.. rectangular.SelectMany(static offset => new[] { (offset, 0), (offset, 1) })],
                },
                IntegerCheckProof = new(header.Instructions, Offsets(CilOperation.Divide), Offsets(CilOperation.AddChecked)),
            };
        }
    }
}
