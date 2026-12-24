// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.DynamicCasts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DynamicCasts;

public sealed class DynamicCastHelperResolverTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void AHelperIsResolvedOnceForItsNameAndArguments()
    {
        var fixture = Helpers();
        var resolver = Resolver(fixture);

        var plain = resolver.Resolve("IsInstance", []);
        var closed = resolver.Resolve("IsInstance", [Int]);

        Assert.Equal("IsInstance", plain.Definition.Name);
        Assert.Equal([Int], closed.MethodArguments);
        Assert.Same(plain, resolver.Resolve("IsInstance", []));
        Assert.Same(closed, resolver.Resolve("IsInstance", [Int]));
        Assert.Equal(2, fixture.Resolved);
    }

    [Fact]
    public void RejectsAMissingName() => Assert.Throws<ArgumentException>(() => Resolver(Helpers()).Resolve("", []));

    private static DeclaredTypeFixture Helpers()
    {
        var name = DynamicCastHelperResolver.HelpersType;
        var dot = name.LastIndexOf('.');
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference);
        return new(name[..dot], name[(dot + 1)..], ("Cast", true, signature), ("IsInstance", true, signature));
    }

    private static DynamicCastHelperResolver Resolver(DeclaredTypeFixture fixture) => new(fixture, fixture, fixture, fixture);
}
