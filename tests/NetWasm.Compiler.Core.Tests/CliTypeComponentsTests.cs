// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
namespace NetWasm.Compiler.Core.Tests;

public sealed class CliTypeComponentsTests
{
    private static readonly AssemblyIdentity Assembly = new("components");
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void AnInstantiationIsBuiltFromItsArgumentsAndAWrapperFromItsElement()
    {
        var box = CliTypeIdentity.Named(Assembly, "Fixtures", "Box`1", false);

        Assert.Equal([Int], CliTypeIdentity.GenericInstantiation(box, [Int]).Components.ToArray());
        Assert.Equal([Int], CliTypeIdentity.SzArray(Int).Components.ToArray());
        Assert.Equal([Int], CliTypeIdentity.ManagedByReference(Int).Components.ToArray());
        Assert.Empty(box.Components);
        Assert.Empty(Int.Components);
    }

    [Fact]
    public void ATypeWithoutItsModifiersIsTheOneTheyWrap()
    {
        var modifier = CliTypeIdentity.Named(Assembly, "Fixtures", "IsConst", false);
        var modified = CliTypeIdentity.Modified(CliTypeIdentity.Modified(Int, modifier, false), modifier, true);

        Assert.Same(Int, modified.Unmodified());
        Assert.Same(Int, Int.Unmodified());
    }
}
