// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncRejectionBuilderTests
{
    [Fact]
    public void NamesTheMethodAndWhatItDoesThatIsNotLowered()
    {
        var exception = new RuntimeAsyncRejectionBuilder(new FakeSymbols()).Build(Method("Run"), "awaits inside a handler");

        Assert.Equal(DiagnosticCode.UnsupportedCil, exception.Diagnostic.Code);
        Assert.Contains("that awaits inside a handler, which", exception.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("Sample::Run", exception.Diagnostic.Method);
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncRejectionBuilder(null!));
}
