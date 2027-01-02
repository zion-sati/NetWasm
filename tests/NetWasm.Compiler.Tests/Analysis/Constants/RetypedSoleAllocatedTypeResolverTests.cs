// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class RetypedSoleAllocatedTypeResolverTests
{
    private static readonly CliTypeIdentity First = CliTypeIdentity.Named(new("Sole"), "Tests", "First", isValueType: false);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(new("Sole"), "Tests", "Second", isValueType: false);
    private static readonly CliTypeIdentity Third = CliTypeIdentity.Named(new("Sole"), "Tests", "Third", isValueType: false);

    [Fact]
    public void ATypeInDoubtHasNoSoleClass() =>
        Assert.Equal([First, null, null], new RetypedSoleAllocatedTypeResolver(new Resolver(), new RetypedReferences(Second)).Resolve(null!, [First, Second, Third]));

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new RetypedSoleAllocatedTypeResolver(null!, new RetypedReferences()));
        Assert.Throws<ArgumentNullException>("retypedReferences", () => new RetypedSoleAllocatedTypeResolver(new Resolver(), null!));
    }

    // Each type is its own only class, but the third, which has none.
    private sealed class Resolver : ISoleAllocatedTypeResolver
    {
        public ImmutableArray<CliTypeIdentity?> Resolve(ReachableProgram program, ImmutableArray<CliTypeIdentity> types) =>
            [.. types.Select(static type => type.Equals(Third) ? null : type)];
    }
}
