// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class SpanLengthResolverTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void TheGetterOfTheIndexersSpanIsResolvedOnce()
    {
        var length = MethodSignatureModel.Create(CliValueKind.I4);
        var fixture = new DeclaredTypeFixture("System", "Span`1",
            ("get_Item", false, MethodSignatureModel.Create(CliValueKind.ManagedAddress, CliValueKind.I4)),
            ("get_Length", true, length), ("get_Length", false, length));
        var span = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(DeclaredTypeFixture.Assembly, "System", "Span`1", true), [Int]);
        var indexer = fixture.Instance(0) with { DeclaringType = span };
        var resolver = new SpanLengthResolver(fixture, fixture, fixture, fixture);

        var getter = resolver.Resolve(indexer);

        Assert.Equal(fixture.Type.Methods[2], getter.Definition.Key);
        Assert.Equal([Int], fixture.Context!.Value.TypeArguments);
        Assert.Same(getter, resolver.Resolve(indexer));
        Assert.Equal(1, fixture.Resolved);
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!));
    }
}
