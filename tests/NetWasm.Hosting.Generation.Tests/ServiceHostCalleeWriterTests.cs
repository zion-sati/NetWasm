// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ServiceHostCalleeWriterTests
{
    private readonly ServiceHostCalleeWriter _writer = new(new Dictionary<string, HostExpression> { ["value_kind"] = new("kind") });

    [Theory]
    [InlineData("value_kind", null, "kind")]
    [InlineData("value_kind_2", "value_kind", "kind")]
    [InlineData("value_kind", "value_other", null)]
    [InlineData("value_other", null, null)]
    public void AnOverloadedImportNamesItsFunction(string name, string? function, string? expected) =>
        Assert.Equal(expected, _writer.Write(new HostInteropImport("netwasm.host.v1", name, [], "void") { Function = function })?.Code);

    [Fact]
    public void AnImportOfAnotherModuleIsNoService() =>
        Assert.Null(_writer.Write(new HostInteropImport("app", "value_kind", [], "void")));
}
