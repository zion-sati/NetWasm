// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class UnsupportedHostFeatureFinderTests
{
    [Theory]
    [InlineData("cm32p2|wasi:clocks/system-clock@0.3", "wasi:clocks/system-clock")]
    [InlineData("wasi:random/insecure-seed@0.3.2", "wasi:random/insecure-seed")]
    [InlineData("wasi:cli/exit@0.2.8", null)]
    [InlineData("wasi:cli/exit@0.30", null)]
    [InlineData("app", null)]
    [InlineData("$root", null)]
    public void AModuleNamesItsInterface(string module, string? name) =>
        Assert.Equal(name, new WasmFunctionImport(module, "f").WasiInterface);

    [Theory]
    [InlineData("cm32p2|wasi:clocks/system-clock@0.3", false, true, true, "it uses wasi:clocks/system-clock, and no NetWasmClockGrant item grants it. Add <NetWasmClockGrant Include=\"wall\" /> to the project")]
    [InlineData("cm32p2|wasi:clocks/monotonic-clock@0.3", true, false, true, "it uses wasi:clocks/monotonic-clock, and no NetWasmClockGrant item grants it. Add <NetWasmClockGrant Include=\"monotonic\" /> to the project")]
    [InlineData("cm64p2|wasi:random/random@0.3", true, true, false, "it uses wasi:random/random, and NetWasmRandomness is false. Remove the property to grant random numbers")]
    [InlineData("cm32p2|wasi:clocks/system-clock@0.3", true, false, false, null)]
    [InlineData("cm32p2|wasi:clocks/monotonic-clock@0.3", false, true, false, null)]
    [InlineData("cm32p2|wasi:random/random@0.3", false, false, true, null)]
    [InlineData("cm32p2|wasi:cli/exit@0.3", false, false, false, null)]
    [InlineData("app", false, false, false, null)]
    public void AClockOrRandomSourceNeedsItsGrant(string module, bool wall, bool monotonic, bool random, string? denial)
    {
        var request = Request(new WasmFunctionImport(module, "now")) with { Grants = new(wall, monotonic, random, Network: false) };
        Assert.Equal(denial, new UngrantedCapabilityFinder().Find(request));
    }

    [Theory]
    [InlineData("wasi:http/client@0.3.2", false, "it uses wasi:http/client, and NetWasmNetworkPolicy is denyAll. Remove the property to grant the network")]
    [InlineData("cm32p2|wasi:http/types@0.3", false, "it uses wasi:http/types, and NetWasmNetworkPolicy is denyAll. Remove the property to grant the network")]
    [InlineData("wasi:http/client@0.3.2", true, null)]
    public void HttpNeedsTheNetwork(string module, bool network, string? denial)
    {
        var request = Request(new WasmFunctionImport(module, "f")) with { Grants = new(false, false, false, network) };
        Assert.Equal(denial, new UngrantedCapabilityFinder().Find(request));
    }

    [Fact]
    public void ServingAnInterfaceDoesNotUndoItsDenial()
    {
        var request = Request(new WasmFunctionImport("cm32p2|wasi:random/random@0.3", "get-random-u64")) with
        {
            Grants = HostGrants.All with { Randomness = false },
            ServedInterfaces = [new("wasi:random/random", null)],
        };
        Assert.Equal("it uses wasi:random/random, and NetWasmRandomness is false. Remove the property to grant random numbers",
            new UngrantedCapabilityFinder().Find(request));
    }

    [Fact]
    public void EverythingIsGrantedUnlessARequestSaysOtherwise() =>
        Assert.Equal(new HostGrants(true, true, true, true), Request().Grants);

    [Fact]
    public void TheFirstAnswerIsGiven()
    {
        Assert.Equal("b", new FirstUnsupportedHostFeatureFinder([new Answer(null), new Answer("b"), new Answer("c")]).Find(Request()));
        Assert.Null(new FirstUnsupportedHostFeatureFinder([new Answer(null)]).Find(Request()));
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        Assert.Throws<ArgumentException>("finders", () => new FirstUnsupportedHostFeatureFinder(default));
        Assert.Throws<ArgumentNullException>("request", () => new FirstUnsupportedHostFeatureFinder([]).Find(null!));
        Assert.Throws<ArgumentNullException>("request", () => new UngrantedCapabilityFinder().Find(null!));
    }

    private static JavaScriptHostRequest Request(params WasmFunctionImport[] imports) =>
        new(new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [.. imports], "");

    private sealed class Answer(string? value) : IUnsupportedHostFeatureFinder
    {
        public string? Find(JavaScriptHostRequest request) => value;
    }
}
