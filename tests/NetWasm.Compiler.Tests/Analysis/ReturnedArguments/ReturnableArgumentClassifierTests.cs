// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnableArgumentClassifierTests
{
    private static readonly CliTypeIdentity[] References = [Ref(Number), Ref(Number)];

    [Fact]
    public void AReferenceTheCalleeOnlyUsesIsReturnable()
    {
        var body = Body(References, [], new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreArgument, 1).Return());
        var lifetimes = new Lifetimes();
        var classifier = new ReturnableArgumentClassifier(new CalleeBodies(body), lifetimes);

        Assert.True(classifier.CanReturn(body.MethodInstance!, 0));
        Assert.True(classifier.CanReturn(body.MethodInstance!, 0));
        Assert.Equal(1, lifetimes.Asked);
        Assert.False(classifier.CanReturn(body.MethodInstance!, 1));
    }

    [Fact]
    public void AnyOtherIsNot()
    {
        var addressed = Body(References, [], new CilBuilder().ArgumentAddress(0).Op(CilOperation.Pop).Return());
        Assert.False(new ReturnableArgumentClassifier(new CalleeBodies(addressed), new Lifetimes()).CanReturn(addressed.MethodInstance!, 0));
        Assert.False(new ReturnableArgumentClassifier(new CalleeBodies(), new Lifetimes()).CanReturn(addressed.MethodInstance!, 1));
        Assert.False(new ReturnableArgumentClassifier(new CalleeBodies(addressed), new Lifetimes((addressed.MethodInstance!, 1))).CanReturn(addressed.MethodInstance!, 1));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnableArgumentClassifier(null!, new Lifetimes()));
        Assert.Throws<ArgumentNullException>(() => new ReturnableArgumentClassifier(new CalleeBodies(), null!));
        Assert.Throws<ArgumentNullException>(() => new ReturnableArgumentClassifier(new CalleeBodies(), new Lifetimes()).CanReturn(null!, 0));
    }
}
