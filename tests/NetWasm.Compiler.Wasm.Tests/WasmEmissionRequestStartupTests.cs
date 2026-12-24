// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class WasmEmissionRequestStartupTests
{
    private static readonly MethodDefinitionModel Main = new FakeProgram().GetMethod(EntryKey);

    [Fact]
    public void OnlyAProcessEntryRunsTheStartupPreflights()
    {
        Assert.True(Request(Main, WasmEntryPointProfile.Process).RunsStartupPreflights);
        Assert.False(Request(null, WasmEntryPointProfile.Process).RunsStartupPreflights);
        Assert.False(Request(Main, WasmEntryPointProfile.Internal).RunsStartupPreflights);
        Assert.False(Request(Main, WasmEntryPointProfile.None).RunsStartupPreflights);
    }

    [Theory]
    [InlineData(CanonicalAbiFunctionKind.Function, false)]
    [InlineData(CanonicalAbiFunctionKind.ExportedResourceDestructor, false)]
    [InlineData(CanonicalAbiFunctionKind.ExportedResourceDrop, true)]
    public void AModuleWithSynchronousExportsLoadsNoSymbols(CanonicalAbiFunctionKind kind, bool loads)
    {
        var request = Request(null, WasmEntryPointProfile.Process, kind);

        Assert.Equal(loads, request.LoadsSymbols);
        Assert.True((request with { UseJavaScriptExportBoundary = true }).LoadsSymbols);
        Assert.True((request with { EntryPoint = Main }).LoadsSymbols);
    }

    private static WasmEmissionRequest Request(MethodDefinitionModel? entryPoint, WasmEntryPointProfile profile,
        CanonicalAbiFunctionKind? export = null) => CreateEmissionRequest() with
        {
            EntryPoint = entryPoint,
            EntryPointProfile = profile,
            ComponentContract = export is not { } kind
                ? ComponentBoundaryContract.Empty
                : new("test:package", "world", [], [new("api", "run", EntryKey, [], null) { Kind = kind }]),
        };
}
