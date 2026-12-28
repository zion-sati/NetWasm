// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class AssignedDefinitionsTests
{
    [Fact]
    public void AreEqualWithTheSameTokensNamesAndFields()
    {
        var assigned = Assigned(0x04000002, "<>c", 0x04000002);

        Assert.Equal(assigned, Assigned(0x04000002, "<>c", 0x04000002));
        Assert.Equal(assigned.GetHashCode(), Assigned(0x04000002, "<>c", 0x04000002).GetHashCode());
        Assert.NotEqual(assigned, Assigned(0x04000003, "<>c", 0x04000002));
        Assert.NotEqual(assigned, Assigned(0x04000002, "<>d", 0x04000002));
        Assert.NotEqual(assigned, Assigned(0x04000002, "<>c", 0x04000003));
        Assert.NotEqual(assigned, AssignedDefinitions.Image);
        Assert.False(assigned.Equals(null));
    }

    [Fact]
    public void NamesAreEqualOfTheSameDefinitions()
    {
        var names = new DefinitionNames(new Dictionary<int, string> { [1] = "a", [2] = "b" });

        Assert.Equal(names, new DefinitionNames(new Dictionary<int, string> { [2] = "b", [1] = "a" }));
        Assert.NotEqual(names, new DefinitionNames(new Dictionary<int, string> { [1] = "a", [3] = "b" }));
        Assert.NotEqual(names, new DefinitionNames(new Dictionary<int, string> { [1] = "a" }));
        Assert.False(names.Equals(null));
    }

    private static AssignedDefinitions Assigned(int token, string name, int field) =>
        new(new(new Dictionary<int, int> { [0x04000001] = token }), new(new Dictionary<int, string> { [0x02000001] = name })) { FieldsBesideObjects = new[] { field }.ToFrozenSet() };
}
