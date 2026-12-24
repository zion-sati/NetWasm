// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedCallBoxerTests
{
    private static readonly CliTypeIdentity Boxed = Named("Value", true);

    private static CilMethodBody Sample() =>
        Body(
            new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()),
            Prefix(Boxed, 1),
            Call(CilOperation.CallVirtual, new CilOperand.Entity(Key(10)), 2),
            new CilInstruction(3, 4, CilOperation.Nop, new CilOperand.None()));

    [Fact]
    public void ThePrefixBecomesTheArgumentsInNewLocalsTheValueBoxedAndTheArgumentsBack()
    {
        var body = Sample();

        var boxed = new ConstrainedCallBoxer().Box(body, [new BoxedConstrainedCall(1, Boxed, [IntType, LongType])]);

        Assert.Equal(
            [
                CilOperation.Nop, CilOperation.StoreLocal, CilOperation.StoreLocal, CilOperation.LoadObject, CilOperation.Box,
                CilOperation.LoadLocal, CilOperation.LoadLocal, CilOperation.CallVirtual, CilOperation.Nop,
            ],
            boxed.Instructions.Select(instruction => instruction.Operation).ToArray());
        Assert.Equal(
            new CilOperand[]
            {
                new CilOperand.None(), new CilOperand.Index(2), new CilOperand.Index(1), new CilOperand.TypeIdentity(Boxed),
                new CilOperand.TypeIdentity(Boxed), new CilOperand.Index(1), new CilOperand.Index(2), new CilOperand.Entity(Key(10)),
                new CilOperand.None(),
            },
            boxed.Instructions.Select(instruction => instruction.Operand).ToArray());
        Assert.Equal([CliValueKind.I4, CliValueKind.I4, CliValueKind.I8], boxed.Locals.ToArray());
        Assert.Equal(
            [body.LocalSignatureTypes[0], IntType, LongType],
            boxed.LocalSignatureTypes.ToArray());
    }

    [Fact]
    public void ACallWithNoArgumentsBoxesTheValueAlone()
    {
        var boxed = new ConstrainedCallBoxer().Box(Sample(), [new BoxedConstrainedCall(1, Boxed, [])]);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadObject, CilOperation.Box, CilOperation.CallVirtual, CilOperation.Nop],
            boxed.Instructions.Select(instruction => instruction.Operation).ToArray());
        Assert.Single(boxed.Locals);
    }

    [Fact]
    public void EachBoxedCallGetsLocalsOfItsOwn()
    {
        var body = Body(
            Prefix(Boxed, 0),
            Call(CilOperation.CallVirtual, new CilOperand.Entity(Key(10)), 1),
            Prefix(Boxed, 2),
            Call(CilOperation.CallVirtual, new CilOperand.Entity(Key(10)), 3));

        var boxed = new ConstrainedCallBoxer().Box(body, [new BoxedConstrainedCall(0, Boxed, [IntType]), new BoxedConstrainedCall(2, Boxed, [LongType])]);

        Assert.Equal([CliValueKind.I4, CliValueKind.I4, CliValueKind.I8], boxed.Locals.ToArray());
        var stores = boxed.Instructions.Where(instruction => instruction.Operation == CilOperation.StoreLocal)
            .Select(instruction => ((CilOperand.Index)instruction.Operand).Value).ToArray();
        Assert.Equal([1, 2], stores);
    }
}
