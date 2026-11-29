// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A MemberwiseClone of the receiver has the receiver's type, so a virtual call on the clone takes the receiver's
// targets. Under the receiver flow audit, which checks each dispatched receiver against what the analysis found, the
// program runs as desktop runs it.
public sealed class ReceiverFlowCloneCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public abstract class Shape
        {
            public abstract int Area();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Shape Copy() => (Shape)MemberwiseClone();
        }

        public sealed class Square : Shape
        {
            public int Side;
            public override int Area() => Side * Side;
        }

        public sealed class Circle : Shape
        {
            public override int Area() => 3;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Shape[] shapes = [new Square { Side = input }, new Circle()];
                var total = 0;
                foreach (var shape in shapes) total = total * 10 + shape.Copy().Area();
                return total;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AVirtualCallOnACloneTakesTheReceiversTargets(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ReceiverFlowClone_{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization)
        {
            ReceiverFlowAudit = true,
        });

        Assert.Equal(9 * 10 + 3, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }
}
