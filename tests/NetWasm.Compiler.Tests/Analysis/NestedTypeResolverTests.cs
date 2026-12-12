// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class NestedTypeResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Nesting");

    [Fact]
    public void ATypesNestedTypesAreTheOnesDeclaredDirectlyInIt()
    {
        var outer = Type(1, null);
        var inner = Type(2, outer.Key);
        var deepest = Type(3, inner.Key);
        var sibling = Type(4, outer.Key);
        var resolver = new NestedTypeResolver([outer, inner, deepest, sibling]);

        Assert.Equal([inner.Key, sibling.Key], resolver.NestedIn(outer.Key));
        Assert.Equal([deepest.Key], resolver.NestedIn(inner.Key));
        Assert.Empty(resolver.NestedIn(deepest.Key));
        Assert.Throws<ArgumentNullException>(() => new NestedTypeResolver(null!));
    }

    private static TypeDefinitionModel Type(int row, EntityKey? declaringType) =>
        new(new EntityKey(Assembly, 0x02000000 + row), "Fixture", $"T{row}", false, [], []) { DeclaringType = declaringType };
}
