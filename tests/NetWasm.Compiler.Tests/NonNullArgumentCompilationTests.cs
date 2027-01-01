// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A managed address every caller passes that of a local, a field, an array element or a static is not null, so the
// method reads and writes through it unchecked, and a loop reading it once a call is not copied behind a test of it. A
// method one caller passes a null address keeps its check, which throws NullReferenceException there as at O0. The
// expected results are desktop .NET 11's.
public sealed class NonNullArgumentCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        public sealed class Holder
        {
            public int Value;
            // An instance method's address parameter, which follows the receiver.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public void AddTo(ref int total) => total += Value;
        }
        public static class EntryPoint
        {
            private static int s_count = 3;
            // Every caller passes a local's address for x and flag: neither is checked, so the loop, which runs once a call
            // once x has converged, is not copied behind a test of x.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Converge(ref double x, double tolerance, int limit, out int flag)
            {
                flag = 0;
                for (var n = 1; n <= limit; n++)
                {
                    var value = x * x - 2;
                    if (Math.Abs(value) < tolerance)
                        break;
                    x -= value / (2 * x);
                }
                flag = 2;
            }
            // One caller passes a null address, the other a local's: the access is checked, and throws for the null one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(ref int value, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++)
                    sum += value + i;
                return sum;
            }
            // Passes its parameter on: one caller passes a null address, so Scale's access is checked too.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Forward(ref int value, int count) => Scale(ref value, count) + 1;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Scale(ref int value, int count)
            {
                var sum = 0;
                for (var i = 1; i <= count; i++)
                    sum += value * i;
                return sum;
            }
            // The address of an object's field, an array element and a static.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Bump(ref int value, int by) => value += by;
            public static int Run(int input)
            {
                var x = 1.0 + (input & 7);
                long total = 0;
                for (var i = 0; i < 40; i++)
                {
                    Converge(ref x, 1e-12, 10, out var flag);
                    total += flag;
                }
                var local = input;
                var sum = Read(ref local, 3 + (input & 3)) + Forward(ref local, 2 + (input & 1));
                if (input < 0)
                {
                    try
                    {
                        sum += Read(ref Unsafe.NullRef<int>(), 2);
                    }
                    catch (NullReferenceException)
                    {
                        sum += 7000;
                    }
                    try
                    {
                        sum += Forward(ref Unsafe.NullRef<int>(), 3);
                    }
                    catch (NullReferenceException)
                    {
                        sum += 900;
                    }
                }
                s_count = 3 + (input & 1);
                var holder = new Holder { Value = input };
                var array = new int[3];
                Bump(ref holder.Value, 5);
                Bump(ref array[input & 1], 9);
                Bump(ref s_count, input & 15);
                var added = input & 3;
                holder.AddTo(ref added);
                return unchecked((int)(total * 31 + (long)(x * 1e9)) ^ sum * 17 ^ holder.Value * 13 ^ array[0] * 11 ^ array[1] ^ s_count * 7 ^ added * 3);
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O0 },
    };

    // Desktop .NET 11.0.0's results; a negative input passes Read, and through Forward Scale, a null address.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 1414215958), (1, 1414215738), (2, 1414215841), (3, 1414216303), (5, 1414216246), (77, 1414205022),
            (255, 1414265731), (-1, 1414083879), (-3, 1414083090), (-40000, -1416705998), (40000, 1416840086)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void AnAddressNoCallerPassesNullIsNotCheckedAndANullOneStillThrows(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"NonNullArguments_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset,
            // The variables stay in memory, or a callee would take and return them by value and these methods have no address left.
            OptimizationOverrides: preset == FinalWasmOptimization.O0 ? null : new(AddressTakenValuePromotion: NetWasm.Compiler.ComponentModel.Optimization.ManagedAddressTakenValuePromotion.Disabled)));

        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
        if (preset == FinalWasmOptimization.O0) return;
        var converge = Method(result, "Converge");
        Assert.Contains(0, converge.NonNullArguments);
        Assert.Contains(3, converge.NonNullArguments);
        Assert.Contains(0, Method(result, "Bump").NonNullArguments);
        Assert.Contains(1, Method(result, "AddTo", "Holder").NonNullArguments);
        Assert.DoesNotContain(0, Method(result, "Read").NonNullArguments);
        // Scale's one caller passes on a parameter one of its own callers passes null.
        Assert.DoesNotContain(0, Method(result, "Scale").NonNullArguments);
        // Converge's loop runs as written, not also as a copy behind a test of x.
        Assert.Single(converge.Instructions,
            static instruction => instruction.Operand is CilOperand.BranchTarget { Offset: var to } && to <= instruction.Offset);
    }

    private static CilMethodBody Method(CompilationResult result, string name, string type = "EntryPoint") =>
        Assert.Single(result.Program.Methods.Values, method => method.Method.Definition.LoopTwinOf is null &&
            method.Method.DeclaringType.FullName == type && method.Method.Definition.Name == name).Body;
}
