// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class DispatchCallSiteReaderTests
{
    private static readonly MethodInstanceModel Declaration =
        Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));

    [Theory]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.Call)]
    public void ACallReadsTheSitePlannedForItsCallerAndOffset(CilOperation operation)
    {
        var site = Site(Declaration);

        Assert.Same(site, new DispatchCallSiteReader().Read(
            Request(Declaration, [CliValueKind.ManagedReference], 1, operation, site: site).Instruction));
    }

    [Theory]
    [InlineData(CilOperation.NewObject, true, "call or callvirt instruction")]
    [InlineData(CilOperation.CallVirtual, false, "caller method identity")]
    [InlineData(CilOperation.CallVirtual, true, "planned call site")]
    public void AnythingElseIsACompilerError(CilOperation operation, bool named, string message)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new DispatchCallSiteReader().Read(
            Request(Declaration, [CliValueKind.ManagedReference], 1, operation, named).Instruction));

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsARequest() =>
        Assert.Throws<ArgumentNullException>(() => new DispatchCallSiteReader().Read(null!));
}
