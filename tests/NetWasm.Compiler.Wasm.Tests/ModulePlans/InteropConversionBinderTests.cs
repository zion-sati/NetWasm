// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class InteropConversionBinderTests
{
    private static readonly InteropImportPlan Interop = new([], default, default, default, default);

    private static readonly FunctionIndexMap Indices = new(
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Key(0x06000050), new(41)),
        ImmutableDictionary<string, WasmFunctionIndex>.Empty,
        ImmutableDictionary<string, WasmFunctionIndex>.Empty,
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExportsOfferJavaScriptErrorsBackWhereTheProgramMakesThem(bool produces)
    {
        var bound = new InteropConversionBinder().Bind(Interop, Request() with { ProducesJavaScriptErrors = produces }, Indices);

        Assert.Equal(produces, bound.RequiresExportFailure);
        Assert.Empty(bound.Conversions);
    }

    [Fact]
    public void AConversionIsItsDefinitionsFunction()
    {
        var bound = new InteropConversionBinder().Bind(Interop, Request() with
        {
            JavaScriptConversions = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("convert", Instance(0x06000050)),
        }, Indices);

        Assert.Equal([new("convert", 41)], bound.Conversions);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var binder = new InteropConversionBinder();
        Assert.Throws<ArgumentNullException>(() => binder.Bind(null!, Request(), Indices));
        Assert.Throws<ArgumentNullException>(() => binder.Bind(Interop, null!, Indices));
        Assert.Throws<ArgumentNullException>(() => binder.Bind(Interop, Request(), null!));
    }
}
