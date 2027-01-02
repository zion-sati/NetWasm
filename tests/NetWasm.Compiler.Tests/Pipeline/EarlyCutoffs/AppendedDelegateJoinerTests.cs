// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedDelegateJoinerTests
{
    // A call names the Invoke of a generic type by its instance, and that of another by its definition.
    [Fact]
    public void ACallFindsTheFunctionsOfTheTypes()
    {
        var plans = Plans(Program());
        var functions = plans.Target.FunctionIndices with { DelegateInvokeHelpers = Named(("Had", 3)), DelegateMulticastHelpers = Named(("Had", 4)) };
        plans = plans with { Target = plans.Target with { FunctionIndices = functions } };

        var joined = new AppendedDelegateJoiner().Join(plans,
            [new("Plain", new(new(App, 0x06000008)), 20, 22), new("Each<int>", new(new(App, 0x06000009), "Each<int>::Invoke"), 21, 23)]).Target.FunctionIndices;

        Assert.Equal(Named(("Had", 3), ("Plain", 20), ("Each<int>", 21)), joined.DelegateInvokeHelpers);
        Assert.Equal(Named(("Had", 4), ("Plain", 22), ("Each<int>", 23)), joined.DelegateMulticastHelpers);
        Assert.Equal((new EntityKey(App, 0x06000008), new WasmFunctionIndex(20)), Pair(Assert.Single(joined.DelegateInvokeMethods)));
        Assert.Equal(("Each<int>::Invoke", new WasmFunctionIndex(21)), Pair(Assert.Single(joined.ConstructedDelegateInvokeMethods)));
    }

    [Fact]
    public void PlansWithoutAnyStayTheSame()
    {
        var plans = Plans(Program());

        Assert.Same(plans, new AppendedDelegateJoiner().Join(plans, []));
        Assert.Throws<ArgumentNullException>("plans", () => new AppendedDelegateJoiner().Join(null!, []));
    }

    private static (TKey, TValue) Pair<TKey, TValue>(KeyValuePair<TKey, TValue> pair) => (pair.Key, pair.Value);

    private static ImmutableDictionary<string, WasmFunctionIndex> Named(params (string Name, int Index)[] functions) =>
        functions.ToImmutableDictionary(static function => function.Name, static function => new WasmFunctionIndex(function.Index));
}
