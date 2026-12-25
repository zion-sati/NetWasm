// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class FieldOverwriteTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly FieldOwner Owner = new((true, 0), new(Assembly, 0x02000001));

    // By where the field lives, what it holds and which slot's pointer it was reached through.
    [Theory]
    [InlineData("Object", "Values", "Object", "Values", true)]
    [InlineData("Object", "Values", "Pointed", "Values", true)]
    [InlineData("Object", "Values", "Slot", "Values", false)]
    [InlineData("Pointed", "Values", "Object", "Values", false)]
    [InlineData("Object", "Values", "Object", "References", false)]
    [InlineData("Object", "Values", "Object", "Either", true)]
    [InlineData("Object", "Either", "Object", "References", true)]
    public void AStoreMayChangeWhatItsPlaceAndStorageReach(string from, string stored, string container, string held, bool expected)
    {
        var overwrite = new FieldOverwrite(Enum.Parse<FieldContainer>(from), Enum.Parse<FieldStorage>(stored));

        Assert.Equal(expected, overwrite.MayChange(Enum.Parse<FieldContainer>(container), Enum.Parse<FieldStorage>(held), Owner));
    }

    [Fact]
    public void AStoreSparesTheFieldsOfItsOwnerOnly()
    {
        var overwrite = new FieldOverwrite(FieldContainer.Object, FieldStorage.Values) { Spared = Owner };

        Assert.False(overwrite.MayChange(FieldContainer.Object, FieldStorage.Values, Owner));
        Assert.True(overwrite.MayChange(FieldContainer.Object, FieldStorage.Values, Owner with { Slot = (true, 1) }));
        Assert.True(overwrite.MayChange(FieldContainer.Object, FieldStorage.Values, null));
    }
}
