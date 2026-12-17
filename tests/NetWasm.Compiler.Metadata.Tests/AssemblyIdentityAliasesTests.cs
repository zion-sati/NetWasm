// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class AssemblyIdentityAliasesTests
{
    [Fact]
    public void CanonicalizesAliasesAndPreservesUnmappedIdentities()
    {
        var aliases = new AssemblyIdentityAliases(
            ImmutableDictionary<string, string>.Empty.Add(
                "Reference",
                "Implementation"));

        Assert.Equal(
            new AssemblyIdentity("Implementation"),
            aliases.Canonicalize(new AssemblyIdentity("Reference")));
        Assert.Equal(
            new AssemblyIdentity("Unmapped"),
            aliases.Canonicalize(new AssemblyIdentity("Unmapped")));
        Assert.Equal(
            new AssemblyIdentity("Reference"),
            AssemblyIdentityAliases.Empty.Canonicalize(
                new AssemblyIdentity("Reference")));
        Assert.Equal(
            new AssemblyIdentity("Reference"),
            default(AssemblyIdentityAliases).Canonicalize(
                new AssemblyIdentity("Reference")));
    }

    // The assemblies named besides the program's own: each alias and each assembly that forwards a type.
    [Fact]
    public void NamesEachAliasAndEachForwardingAssembly()
    {
        var forwarders = ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>.Empty
            .Add((new AssemblyIdentity("Facade"), "N.T"), new AssemblyIdentity("Implementation"));
        var aliases = ImmutableDictionary<string, string>.Empty.Add("Reference", "Implementation");

        Assert.Equal(["Reference", "Facade"], new AssemblyIdentityAliases(aliases, forwarders).AssemblyNames);
        Assert.Equal(["Reference"], new AssemblyIdentityAliases(aliases).AssemblyNames);
        Assert.Empty(AssemblyIdentityAliases.Empty.AssemblyNames);
        Assert.Empty(default(AssemblyIdentityAliases).AssemblyNames);
    }

    [Fact]
    public void RejectsNullAliasMaps()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new AssemblyIdentityAliases(null!));
    }
}
