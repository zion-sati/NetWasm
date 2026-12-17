// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Core.Tests.UnsafeAccessors;

public sealed class UnsafeAccessorTypeTranslationsTests
{
    [Fact]
    public void PositionsMapToTheReturnValueAndParameters()
    {
        var translations = new UnsafeAccessorTypeTranslations(["Return, A", null, "Second, B"]);

        Assert.Equal("Return, A", translations.Return);
        Assert.Null(translations.Parameter(0));
        Assert.Equal("Second, B", translations.Parameter(1));
        Assert.Null(translations.Parameter(2));
    }

    [Fact]
    public void AnEmptyListTranslatesNothing()
    {
        var translations = new UnsafeAccessorTypeTranslations([]);

        Assert.Null(translations.Return);
        Assert.Null(translations.Parameter(0));
    }

    // Declarations decoded twice from the same metadata compare equal, as method identities require.
    [Fact]
    public void EqualityComparesTheNames()
    {
        var first = new UnsafeAccessorTypeTranslations([null, "Owner, A"]);
        var same = new UnsafeAccessorTypeTranslations([null, "Owner, A"]);
        var other = new UnsafeAccessorTypeTranslations(["Owner, A"]);

        Assert.True(first.Equals(same));
        Assert.True(first.Equals((object)same));
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.False(first.Equals(other));
        Assert.False(first.Equals(null));
        Assert.False(first.Equals("Owner, A"));
        Assert.Equal(new UnsafeAccessorDeclaration(2, null, false, false, first),
            new UnsafeAccessorDeclaration(2, null, false, false, same));
        Assert.True(new UnsafeAccessorDeclaration(2, null, false, false, first).HasTypeTranslation);
        Assert.False(new UnsafeAccessorDeclaration(2, null, false, false).HasTypeTranslation);
    }

    // In parameters decide whether an accessor stores a translated byref back, so they are part of the identity.
    [Fact]
    public void InParametersAreReportedAndCompared()
    {
        var plain = new UnsafeAccessorTypeTranslations([null, "Owner&, A", "Owner&, A"]);
        var marked = new UnsafeAccessorTypeTranslations([null, "Owner&, A", "Owner&, A"]) { InParameters = [1] };
        var same = new UnsafeAccessorTypeTranslations([null, "Owner&, A", "Owner&, A"]) { InParameters = [1] };
        Assert.False(plain.IsIn(0));
        Assert.False(marked.IsIn(0));
        Assert.True(marked.IsIn(1));
        Assert.Empty(plain.InParameters);
        Assert.True(marked.Equals(same));
        Assert.Equal(marked.GetHashCode(), same.GetHashCode());
        Assert.False(marked.Equals(plain));
        Assert.NotEqual(marked.GetHashCode(), plain.GetHashCode());
    }

    // A position without a readable name decides how the accessor fails, so unreadable names are part of the identity
    // and count as positions.
    [Fact]
    public void UnreadableNamesAreCountedAndCompared()
    {
        var plain = new UnsafeAccessorTypeTranslations([null, "Owner, A"]);
        var unreadable = new UnsafeAccessorTypeTranslations([null, "Owner, A"])
        {
            UnreadableNames = [new(3, UnsafeAccessorTypeNameError.InvalidBlob)],
        };
        var same = new UnsafeAccessorTypeTranslations([null, "Owner, A"])
        {
            UnreadableNames = [new(3, UnsafeAccessorTypeNameError.InvalidBlob)],
        };
        var overflow = new UnsafeAccessorTypeTranslations([null, "Owner, A"])
        {
            UnreadableNames = [new(3, UnsafeAccessorTypeNameError.Overflow)],
        };
        var earlier = new UnsafeAccessorTypeTranslations([null, "Owner, A"])
        {
            UnreadableNames = [new(0, UnsafeAccessorTypeNameError.Overflow)],
        };

        Assert.Equal(2, plain.PositionCount);
        Assert.Equal(4, unreadable.PositionCount);
        Assert.Equal(2, earlier.PositionCount);
        Assert.Empty(plain.UnreadableNames);
        Assert.True(unreadable.Equals(same));
        Assert.Equal(unreadable.GetHashCode(), same.GetHashCode());
        Assert.False(unreadable.Equals(plain));
        Assert.False(unreadable.Equals(overflow));
        Assert.NotEqual(unreadable.GetHashCode(), plain.GetHashCode());
    }

    [Fact]
    public void ANameListIsRequired() =>
        Assert.Throws<ArgumentException>(() => new UnsafeAccessorTypeTranslations(default(ImmutableArray<string?>)));
}
