// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ReplaceableObjectTypeReaderTests
{
    private static readonly CliTypeIdentity Struct = CliTypeIdentity.Named(new("Boxes"), "Boxes", "Row", true);
    private static readonly BoxedStructReader Boxes = new(new NullableTypeResolver());

    private static CilInstruction Boxing(CliTypeIdentity type) => new(0, 1, CilOperation.Box, new CilOperand.TypeIdentity(type));

    [Fact]
    public void AnObjectAndABoxedStructAreRead()
    {
        var reader = new ReplaceableObjectTypeReader(new Constructions(), Boxes);

        Assert.Equal(Pair, reader.Read(new(0, 1, CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)))));
        Assert.Equal(Struct, reader.Read(Boxing(Struct)));
        Assert.Null(reader.Read(new(0, 1, CilOperation.LoadNull, new CilOperand.None())));
    }

    // A nullable's box may be null, and a class or a type that is not known yet may be no struct.
    [Fact]
    public void AnyOtherBoxIsNot()
    {
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "Nullable`1", true), [Struct]);

        Assert.Null(Boxes.Read(Boxing(nullable)));
        Assert.Null(Boxes.Read(Boxing(CliTypeIdentity.Named(new("Boxes"), "Boxes", "Table", false))));
        Assert.Null(Boxes.Read(Boxing(CliTypeIdentity.GenericInstantiation(Struct, [CliTypeIdentity.GenericParameter(method: false, 0)]))));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BoxedStructReader(null!));
        Assert.Throws<ArgumentNullException>(() => Boxes.Read(null!));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableObjectTypeReader(null!, Boxes));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableObjectTypeReader(new Constructions(), null!));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableObjectTypeReader(new Constructions(), Boxes).Read(null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var constructor } }
                ? new(constructor.DeclaringType, constructor, [])
                : null;
    }
}
