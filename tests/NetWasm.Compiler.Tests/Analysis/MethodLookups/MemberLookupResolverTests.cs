// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class MemberLookupResolverTests
{
    private static readonly LookupAnswer Methods = LookupAnswer.Declined;
    private static readonly LookupAnswer Properties = new(new(LookupWorld.Int, null, null, false, LookupWorld.Int, []), false);
    private static readonly LookupAnswer Fields = new(new(LookupWorld.Text, null, null, false, LookupWorld.Int, []), false);

    [Fact]
    public void AsksTheResolverOfTheKind()
    {
        Assert.Equal(Methods, Resolve(LookupKind.Method));
        Assert.Equal(Properties, Resolve(LookupKind.Property));
        Assert.Equal(Fields, Resolve(LookupKind.Field));
    }

    [Fact]
    public void RejectsAMissingLookup() => Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(LookupWorld.Int, null!));

    private static LookupAnswer Resolve(LookupKind kind) => Resolver().Resolve(LookupWorld.Int, Lookups.Of(kind, "Name", 0));

    private static MemberLookupResolver Resolver() => new(new Fixed(Methods), new Fixed(Properties), new Fixed(Fields));

    private sealed class Fixed(LookupAnswer answer) : IMemberLookupResolver
    {
        public LookupAnswer Resolve(CliTypeIdentity runtimeType, MemberLookup lookup) => answer;
    }
}
