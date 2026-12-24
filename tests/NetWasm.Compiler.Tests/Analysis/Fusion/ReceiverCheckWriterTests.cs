// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class ReceiverCheckWriterTests
{
    private static readonly MethodInstanceModel Items = Method(1, "Items", isStatic: false, Pair);
    private static readonly MethodInstanceModel Above = Method(2, "Above", isStatic: false, Pair, Int32, Int64);

    private static CheckedCalls Write(CilMethodBody body, params int[] calls) =>
        new ReceiverCheckWriter(new OperandMethodResolver()).Write(body, [.. calls]);

    private static CilBuilder Call(CilBuilder code, MethodInstanceModel method, CilOperation operation) =>
        code.Op(operation, new CilOperand.MethodInstance(method));

    [Fact]
    public void ACallvirtsCheckIsWrittenBeforeACall()
    {
        var (body, calls) = Write(Body(Call(new CilBuilder().Load(0), Items, CilOperation.CallVirtual).Return()), 1);

        Assert.Equal("LoadLocal:0 StoreLocal:3 LoadLocal:3 BranchIfTrue->6 LoadNull Throw LoadLocal:3 Call Return", Show(body));
        Assert.Equal([7], calls);
        Assert.Equal(CliValueKind.ManagedReference, body.Locals[3]);
        Assert.Equal(Pair, body.LocalSignatureTypes[3]);
    }

    // The arguments are made before the receiver is checked, and may throw first.
    [Fact]
    public void TheArgumentsAreMadeFirst()
    {
        var code = new CilBuilder().Load(0).Op(CilOperation.LoadInt32, 5).Op(CilOperation.LoadInt32, 6).Op(CilOperation.ConvertInt64);
        var (body, calls) = Write(Body(Call(code, Above, CilOperation.CallVirtual).Return()), 4);

        Assert.Equal("LoadLocal:0 LoadInt32 LoadInt32 ConvertInt64 StoreLocal:5 StoreLocal:4 StoreLocal:3 LoadLocal:3 BranchIfTrue->11 " +
            "LoadNull Throw LoadLocal:3 LoadLocal:4 LoadLocal:5 Call Return", Show(body));
        Assert.Equal([14], calls);
        Assert.Equal([CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I8], body.Locals.Skip(3));
        Assert.Equal([Pair, Int32, Int64], body.LocalSignatureTypes.Skip(3));
    }

    // Each has locals of its own, and the calls that need no check move along.
    [Fact]
    public void EveryCallAskedForIsFound()
    {
        var code = Call(new CilBuilder().Load(0), Items, CilOperation.CallVirtual).Load(1);
        var (body, calls) = Write(Body(Call(Call(code, Items, CilOperation.CallVirtual).Load(0), Items, CilOperation.Call).Return()), 1, 3, 5);

        Assert.Equal([7, 15, 17], calls.Order());
        Assert.All(calls, call => Assert.Equal(CilOperation.Call, body.Instructions[call].Operation));
        Assert.Equal(5, body.Locals.Length);
    }

    [Fact]
    public void NothingElseChanges()
    {
        var body = Body(Call(Call(new CilBuilder().Load(0), Items, CilOperation.CallVirtual).Load(0), Items, CilOperation.Call).Return());
        var calls = ImmutableHashSet.Create(3);

        var (written, found) = new ReceiverCheckWriter(new OperandMethodResolver()).Write(body, calls);

        Assert.Same(body, written);
        Assert.Same(calls, found);
        Assert.Equal(CilOperation.CallVirtual, Write(Body(Call(Call(new CilBuilder().Load(0), Items, CilOperation.CallVirtual).Load(0), Items,
            CilOperation.CallVirtual).Return()), 3).Body.Instructions[1].Operation);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var writer = new ReceiverCheckWriter(new OperandMethodResolver());

        Assert.Throws<ArgumentNullException>(() => new ReceiverCheckWriter(null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, []));
        Assert.Throws<ArgumentNullException>(() => writer.Write(Body(new CilBuilder().Return()), null!));
    }
}
