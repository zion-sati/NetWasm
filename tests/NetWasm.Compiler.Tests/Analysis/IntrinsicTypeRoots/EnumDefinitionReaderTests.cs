// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

public sealed class EnumDefinitionReaderTests
{
    private static readonly TypeDefinitionModel Color = RootShapes.Definition("Color", true) with { IsEnum = true };

    [Fact]
    public void OnlyAnEnumHasADefinition()
    {
        var closed = CliTypeIdentity.GenericInstantiation(RootShapes.Named("Kind", true), [RootShapes.Integer]);
        var reader = new EnumDefinitionReader(new GivenDefinitions(
            (RootShapes.Color, Color), (closed, Color), (RootShapes.Point, RootShapes.Definition("Point", true))));

        Assert.Same(Color, reader.Read(RootShapes.Color));
        Assert.Same(Color, reader.Read(closed));
        Assert.Null(reader.Read(RootShapes.Point));
        // Types no definition is asked for: a class, a primitive, and an instantiation over a type parameter.
        Assert.Null(reader.Read(RootShapes.Node));
        Assert.Null(reader.Read(RootShapes.Integer));
        Assert.Null(reader.Read(CliTypeIdentity.GenericInstantiation(
            RootShapes.Named("Kind", true), [CliTypeIdentity.GenericParameter(false, 0)])));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!));
    }
}
