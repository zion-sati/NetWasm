// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class IteratorCompilationTests
{
    [Fact]
    public void CompilerLowersSynchronousYieldIteratorAndForeachDisposal()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "IteratorFixture",
            """
            using System.Collections.Generic;

            namespace IteratorFixture;

            public static class EntryPoint
            {
                private static int _finallyCount;

                public static int Run(int input)
                {
                    _finallyCount = 0;
                    var total = 0;
                    foreach (var value in Values(input))
                    {
                        total += value;
                        break;
                    }
                    return total + _finallyCount;
                }

                private static IEnumerable<int> Values(int input)
                {
                    try
                    {
                        yield return input;
                        yield return 100;
                    }
                    finally
                    {
                        _finallyCount++;
                    }
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "IteratorFixture.EntryPoint",
            "Run",
            []));

        Assert.Equal(42, ExecuteWithNode(result.ApplicationModule, assets.Directory, 41));
    }

    [Fact]
    public void CompilerLowersYieldBreakAndRunsIteratorFinally()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "YieldBreakFixture",
            """
            using System.Collections.Generic;

            namespace YieldBreakFixture;

            public static class EntryPoint
            {
                private static int _finallyCount;

                public static int Run(int input)
                {
                    _finallyCount = 0;
                    var total = 0;
                    foreach (var value in Values(input)) total += value;
                    return total + _finallyCount;
                }

                private static IEnumerable<int> Values(int input)
                {
                    try
                    {
                        yield return input;
                        if (input > 0) yield break;
                        yield return 100;
                    }
                    finally
                    {
                        _finallyCount++;
                    }
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "YieldBreakFixture.EntryPoint",
            "Run",
            []));

        // The foreach's Dispose runs the iterator's: through its dispatch site, or, where the receiver flow knows the
        // enumerator is only ever the iterator, as a direct call to that method.
        var run = Assert.Single(result.Program.Methods.Values, method =>
            method.Method.DeclaringType.FullName == "YieldBreakFixture.EntryPoint" && method.Method.Definition.Name == "Run");
        var disposeTargets = run.Body.Instructions
            .Where(static instruction => instruction is
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value.Definition.Name: "Dispose" or "System.IDisposable.Dispose" },
            })
            .SelectMany(instruction => result.Program.DispatchCallSites.TryGetValue(
                $"{run.Method.CanonicalName}@{instruction.Offset:x8}", out var site)
                ? site.Targets.Select(static target => target.Method)
                : [((CilOperand.MethodInstance)instruction.Operand).Value])
            .ToArray();
        Assert.NotEmpty(disposeTargets);
        Assert.All(disposeTargets, target => Assert.Equal("System.IDisposable.Dispose", target.Definition.Name));

        Assert.Equal(42, ExecuteWithNode(result.ApplicationModule, assets.Directory, 41));
    }

    [Fact]
    public void CompilerCompletesYieldBreakBeforeEnumeratorDisposal()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "YieldBreakCompletionFixture",
            """
            using System.Collections.Generic;

            namespace YieldBreakCompletionFixture;

            public static class EntryPoint
            {
                private static int _finallyCount;

                public static int Run(int input)
                {
                    _finallyCount = 0;
                    var iterator = Values(input).GetEnumerator();
                    var first = iterator.MoveNext() ? iterator.Current : -1000;
                    var completed = iterator.MoveNext() ? 100 : 0;
                    return first * 100 + completed * 10 + _finallyCount;
                }

                private static IEnumerable<int> Values(int input)
                {
                    try
                    {
                        yield return input;
                        if (input > 0) yield break;
                        yield return 100;
                    }
                    finally
                    {
                        _finallyCount++;
                    }
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "YieldBreakCompletionFixture.EntryPoint",
            "Run",
            []));

        Assert.Equal(4101, ExecuteWithNode(result.ApplicationModule, assets.Directory, 41));
    }
}
