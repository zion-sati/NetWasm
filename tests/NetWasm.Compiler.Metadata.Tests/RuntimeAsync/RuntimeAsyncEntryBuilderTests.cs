// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

public sealed class RuntimeAsyncEntryBuilderTests
{
    [Fact]
    public void AMethodThatReturnsNoTaskHasNoEntry()
    {
        var builder = new RuntimeAsyncEntryBuilder(() => new FakeRuntimeAsyncMembers(), null!, new CilBodyLayout(), null!, new FakeSymbols());

        var failure = Assert.Throws<CompilerException>(() =>
            builder.Build(LoweringFixtures.Method("Run", LoweringFixtures.Integer))).Diagnostic;

        Assert.Equal((DiagnosticCode.UnsupportedCil, "Sample::Run"), (failure.Code, failure.Method));
        Assert.Contains("neither a Task nor a ValueTask", failure.Message);
    }
}
