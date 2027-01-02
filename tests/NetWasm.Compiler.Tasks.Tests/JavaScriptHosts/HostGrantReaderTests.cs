// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.Tests.JavaScriptHosts;

public sealed class HostGrantReaderTests
{
    private readonly HostGrantReader _reader = new();

    [Fact]
    public void ReadsWhatTheProjectGrants()
    {
        Assert.Equal(new HostGrants(false, false, false, false), _reader.Read([], false, "denyAll"));
        Assert.Equal(new HostGrants(true, false, true, false), _reader.Read(["wall"], true, "denyAll"));
        Assert.Equal(new HostGrants(true, true, false, true), _reader.Read(["monotonic", "wall", "wall"], false, "allowAll"));
    }

    [Theory]
    [InlineData("sundial", "denyAll", "NetWasmClockGrant 'sundial' must be wall or monotonic.")]
    [InlineData("wall", "", "NetWasmNetworkPolicy '' must be allowAll or denyAll.")]
    public void RejectsAGrantThatDoesNotExist(string clock, string network, string message) =>
        Assert.Equal(message, Assert.Throws<InvalidTaskInputException>(() => _reader.Read([clock], false, network)).Message);

    [Fact]
    public void NeedsAListOfClocks() => Assert.Throws<ArgumentNullException>("clocks", () => _reader.Read(null!, false, "denyAll"));
}
