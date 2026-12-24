// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Core.CilOperation;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.StructViewBodies;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The forwarder turns the instructions the finder names into nops, keeping every offset, and returns a body the finder
// names nothing in as it is; switched off, it does not ask the finder.
public sealed class StructTemporaryForwarderTests
{
    // ldarg 1; stloc 0; ldloc 0; ret: the store and the read named.
    [Fact]
    public void TheNamedInstructionsBecomeNops()
    {
        var body = Body();

        var forwarded = new StructTemporaryForwarder(new Named(body, [1, 2]), true).Forward(body);

        Assert.Equal([LoadArgument, Nop, Nop, Return], forwarded.Instructions.Select(static instruction => instruction.Operation));
        Assert.All(forwarded.Instructions.Where(static instruction => instruction.Operation == Nop),
            static instruction => Assert.IsType<CilOperand.None>(instruction.Operand));
        // The nops keep their offsets, so no branch moves; the rest of the body is as it was.
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset),
            forwarded.Instructions.Select(static instruction => instruction.Offset));
        Assert.Equal(body.Instructions[0], forwarded.Instructions[0]);
        Assert.Equal(body.Instructions[3], forwarded.Instructions[3]);
        Assert.Equal(body.LocalSignatureTypes, forwarded.LocalSignatureTypes);
    }

    [Fact]
    public void ABodyWithNothingNamedIsReturnedAsItIs()
    {
        var body = Body();

        Assert.Same(body, new StructTemporaryForwarder(new Named(body, []), true).Forward(body));
    }

    [Fact]
    public void SwitchedOffItAsksNothing()
    {
        var body = Body();

        Assert.Same(body, new StructTemporaryForwarder(new Unasked(), false).Forward(body));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>("temporaries", () => new StructTemporaryForwarder(null!, true));
        Assert.Throws<ArgumentNullException>("body", () => new StructTemporaryForwarder(new Named(Body(), []), true).Forward(null!));
    }

    private static CilMethodBody Body()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Matrix, Impl, Matrix, StructViewBodies.Int32), 1);
        return new(method, 8, [CliValueKind.ValueType],
            new CilBuilder().Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Return().Build())
        {
            LocalSignatureTypes = [Matrix],
        };
    }

    private sealed class Unasked : IStructTemporaryFinder
    {
        public ImmutableArray<int> Find(CilMethodBody body) => throw new InvalidOperationException("the finder was asked");
    }

    // Names the given instructions of the one body it expects.
    private sealed class Named(CilMethodBody expected, ImmutableArray<int> found) : IStructTemporaryFinder
    {
        public ImmutableArray<int> Find(CilMethodBody body)
        {
            Assert.Same(expected, body);
            return found;
        }
    }
}
