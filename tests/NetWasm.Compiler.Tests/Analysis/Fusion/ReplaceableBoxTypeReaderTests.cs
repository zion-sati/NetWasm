// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ReplaceableBoxTypeReaderTests
{
    private static readonly CliTypeIdentity Struct = CliTypeIdentity.Named(new("Boxes"), "Boxes", "Row", true);

    [Fact]
    public void ABoxedStructIsReadAndAnObjectAConstructorMakesIsNot()
    {
        var reader = new ReplaceableBoxTypeReader(new BoxedStructReader(new NullableTypeResolver()));

        Assert.Equal(Struct, reader.Read(new(0, 1, CilOperation.Box, new CilOperand.TypeIdentity(Struct))));
        Assert.Null(reader.Read(new(0, 1, CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)))));
    }

    [Fact]
    public void TheBoxReaderIsRequired() => Assert.Throws<ArgumentNullException>("boxes", () => new ReplaceableBoxTypeReader(null!));
}
