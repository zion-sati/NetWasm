// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Delegates;

// Which types have an Invoke is DelegateInvokeMethodTokenRewriterTests' matter.
public sealed class DelegateInvokeResolverTests
{
    private static readonly DeclaredTypeFixture Handler = new("Fixture", "Handler", ("Invoke", false, MethodSignatureModel.Create(CliValueKind.Void)));

    [Fact]
    public void ADelegateTypesInvokeIsFound() => Assert.Equal("Invoke", Resolver().Resolve(Handler.Identity)!.Definition.Name);

    [Fact]
    public void ItNeedsItsCollaboratorsAndAType()
    {
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new DelegateInvokeResolver(null!, Handler, Handler, Handler));
        Assert.Throws<ArgumentNullException>("methods", () => new DelegateInvokeResolver(Handler, null!, Handler, Handler));
        Assert.Throws<ArgumentNullException>("methodInstances", () => new DelegateInvokeResolver(Handler, Handler, null!, Handler));
        Assert.Throws<ArgumentNullException>("symbols", () => new DelegateInvokeResolver(Handler, Handler, Handler, null!));
        Assert.Throws<ArgumentNullException>("type", () => Resolver().Resolve(null!));
    }

    private static DelegateInvokeResolver Resolver() => new(Handler, Handler, Handler, Handler);
}
