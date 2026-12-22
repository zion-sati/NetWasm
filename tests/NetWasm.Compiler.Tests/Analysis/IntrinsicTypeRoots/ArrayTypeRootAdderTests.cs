// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

public sealed class ArrayTypeRootAdderTests
{
    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void TheArrayIsAllocatedAndAValueElementsBoxWhereElementsAreRead(bool readElements, bool isValueType, bool boxed)
    {
        var element = isValueType ? RootShapes.Point : RootShapes.Node;
        var roots = new RuntimeIntrinsicTypeRoots();

        new ArrayTypeRootAdder().Add(element, new(BoxArrayElements: readElements), roots);

        Assert.Equal([element, RootShapes.Array(element)], roots.RuntimeTypes);
        Assert.Equal(boxed ? [RootShapes.Array(element), element] : [RootShapes.Array(element)], roots.AllocatedTypes);
        Assert.Throws<ArgumentNullException>(() => new ArrayTypeRootAdder().Add(null!, default, roots));
        Assert.Throws<ArgumentNullException>(() => new ArrayTypeRootAdder().Add(element, default, null!));
    }
}
