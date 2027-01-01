// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class SharedArrayTargetReaderTests
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly CliTypeIdentity Leaf = CliTypeIdentity.Named(App, "", "Leaf", false), Number = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    [Theory]
    [InlineData("IEnumerable`1", true)]
    [InlineData("ICollection`1", true)]
    [InlineData("IList`1", true)]
    [InlineData("IReadOnlyCollection`1", true)]
    [InlineData("IReadOnlyList`1", true)]
    [InlineData("IEnumerator`1", false)]
    public void AVectorHasTheInterfacesOfItsElement(string name, bool has)
    {
        var type = Of(name, Leaf);

        Assert.Equal(has, new ArrayInterfaceClassifier().IsOfArrays(type));
        Assert.False(new ArrayInterfaceClassifier().IsOfArrays(type.ElementType!));
        Assert.Equal(has ? new SharedArrayTarget(Leaf, 0) : null, Read(type));
    }

    [Fact]
    public void AnArrayConvertsToOneOfItsShapeByTheElement()
    {
        Assert.Equal(new SharedArrayTarget(Leaf, 0), Read(CliTypeIdentity.SzArray(Leaf)));
        Assert.Equal(new SharedArrayTarget(Leaf, 3), Read(CliTypeIdentity.Array(Leaf, 3)));
        Assert.Null(Read(Leaf));
    }

    // The arrays of values have types of their own.
    [Fact]
    public void OnlyAReferenceIsTheElementOfASharedArray()
    {
        Assert.Null(Read(CliTypeIdentity.SzArray(Number)));
        Assert.Null(Read(Of("IList`1", Number)));
        Assert.Null(Read(CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(false, 0))));
        Assert.Null(Read(CliTypeIdentity.SzArray(CliTypeIdentity.Named(App, "System", "SharedArrayElement", false))));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("interfaces", () => new SharedArrayTargetReader(null!));
        Assert.Throws<ArgumentNullException>("type", () => Read(null!));
        Assert.Throws<ArgumentNullException>("type", () => new ArrayInterfaceClassifier().IsOfArrays(null!));
    }

    private static CliTypeIdentity Of(string name, CliTypeIdentity argument) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(App, "System.Collections.Generic", name, false), [argument]);

    private static SharedArrayTarget? Read(CliTypeIdentity type) => new SharedArrayTargetReader(new ArrayInterfaceClassifier()).Read(type);
}
