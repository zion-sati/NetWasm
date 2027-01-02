// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedArgumentBodyReaderTests
{
    private static readonly MethodInstanceModel Callee = Method(1, Number, Ref(Number), Ref(Number));

    [Fact]
    public void ACopyUsesItsArgumentAndReturnsItAfterTheResult()
    {
        var body = Reads(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadObject).Return().Label("other").Op(CilOperation.LoadInt32, 1).Return());

        Assert.Equal(["LoadArgumentAddress 0", "BranchIfTrue", "LoadArgument 1", "LoadObject", "LoadArgument 0", "NewObject M144", "Return", "LoadInt32",
            "LoadArgument 0", "NewObject M144", "Return"], Lines(Copy(body, [0], Number, Number)));
    }

    [Fact]
    public void AMethodWithoutAResultReturnsTheArgumentItself()
    {
        var copy = Copy(Reads(new CilBuilder().Local(CilOperation.LoadArgument, 0).Op(CilOperation.InitializeObject).Return()), [0], Number);

        Assert.Equal(["LoadArgumentAddress 0", "InitializeObject", "LoadArgument 0", "Return"], Lines(copy));
        Assert.Equal(9, copy.MaxStack);
        Assert.NotNull(copy.MethodInstance!.ReturnedArguments);
    }

    [Fact]
    public void AnyOtherMethodsBodyIsTheInnerReaders()
    {
        var body = Reads(new CilBuilder().Return());
        var reader = Reader(body);

        Assert.Same(body, reader.ReadMethodBody(Callee));
        Assert.Same(body, reader.ReadMethodBody(Callee.Definition));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var bodies = new Bodies(Reads(new CilBuilder().Return()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentBodyReader(null!, new TwoValues(), new ReplacedInstructionSplicer()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentBodyReader(bodies, null!, new ReplacedInstructionSplicer()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentBodyReader(bodies, new TwoValues(), null!));
        Assert.Throws<ArgumentNullException>(() => Reader(bodies.Body).ReadMethodBody((MethodInstanceModel)null!));
    }

    private static CilMethodBody Reads(CilBuilder code) => Body([Ref(Number), Ref(Number)], [], code);

    private static CilMethodBody Copy(CilMethodBody body, int[] arguments, params CliTypeIdentity[] values) => Reader(body).ReadMethodBody(
        Callee with { Signature = new(Number, [Number, Ref(Number)]), ReturnedArguments = new([.. arguments], [.. values], Callee.Signature) });

    private static ReturnedArgumentBodyReader Reader(CilMethodBody body) => new(new Bodies(body), new TwoValues(), new ReplacedInstructionSplicer());

    // Asked only for the method itself, with its own signature.
    private sealed class Bodies(CilMethodBody body) : IMethodBodyReader
    {
        public CilMethodBody Body => body;

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => body;

        public CilMethodBody ReadMethodBody(MethodInstanceModel method)
        {
            Assert.Equal((false, Callee.Signature), (method.IsCopy, method.Signature));
            return body;
        }
    }
}
