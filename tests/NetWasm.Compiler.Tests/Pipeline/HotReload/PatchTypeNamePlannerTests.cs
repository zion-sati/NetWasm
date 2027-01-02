// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class PatchTypeNamePlannerTests
{
    private static readonly ImmutableArray<RuntimeTypeSymbol> Types = [new(9, "Inner", "Some", "Some.Outer+Inner", "Some.Outer+Inner"), new(4, "Plain", null, "Plain", "Plain")];
    private static readonly byte[] File = new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, new('0', 32),
        [new(4, ["Plain", null, "Plain", "Plain"]), new(9, ["Inner", "Some", "Some.Outer+Inner", "Some.Outer+Inner"])]).Bytes;

    private readonly PatchTypeNamePlanner _planner = new(new SymbolSidecarWriter());

    [Theory]
    [InlineData(128, 128)]
    [InlineData(129, 136)]
    public void TheNamesAreAFileTheReceiverIsCalledWith(int next, int address)
    {
        var told = _planner.Plan(Types, 77, next, address + File.Length)!;

        var call = Assert.Single(told.Calls);
        Assert.Equal(77, call.Function);
        Assert.Equal([new PatchStartArgument(address, IsAddress: true), new PatchStartArgument(File.Length)], call.Arguments);
        var text = Assert.Single(told.Texts);
        Assert.Equal(address, text.Address);
        Assert.Equal(File, text.Data);
        Assert.Null(_planner.Plan(Types, 77, next, address + File.Length - 1));
    }

    [Fact]
    public void NeedsItsWriter() => Assert.Throws<ArgumentNullException>("sidecars", () => new PatchTypeNamePlanner(null!));
}
