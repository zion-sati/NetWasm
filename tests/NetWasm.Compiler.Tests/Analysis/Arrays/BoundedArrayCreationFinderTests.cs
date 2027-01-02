// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static CompilerTestSupport;

public sealed class BoundedArrayCreationFinderTests
{
    [Theory]
    [InlineData("new int[2, 3]", false)]
    [InlineData("(int[,])System.Array.CreateInstance(typeof(int), 2, 3)", false)]
    [InlineData("(int[,])new int[2, 3].Clone()", false)]
    [InlineData("(int[,])System.Array.CreateInstance(typeof(int), new[] { 2, 3 }, new[] { 1, 1 })", true)]
    [InlineData("(int[,])System.Array.CreateInstanceFromArrayType(typeof(int[,]), new[] { 2, 3 }, new[] { 1, 1 })", true)]
    [InlineData("Bounded(1, 2, 1, 3)", true)]
    [InlineData("System.Array.CreateInstance(typeof(int), new[] { 2 }, new[] { 1 })", true)]
    public void FindsEveryWayToAnArrayWithLowerBounds(string created, bool finds)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("Created", $$"""
            using System.Runtime.CompilerServices;
            public static class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,] Bounded(int first, int rows, int second, int columns);
                public static int Run(int input) => ({{created}}).Length + input;
            }
            """, TestAssets.RepositorySdkVersion, "latest");

        var program = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O1)).Program;

        Assert.Equal(finds, new BoundedArrayCreationFinder().Finds(program));
    }

    [Fact]
    public void RejectsAMissingProgram() =>
        Assert.Throws<ArgumentNullException>(() => new BoundedArrayCreationFinder().Finds(null!));
}
