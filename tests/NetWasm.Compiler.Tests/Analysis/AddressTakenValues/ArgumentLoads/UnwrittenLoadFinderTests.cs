// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Core;
using Xunit;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class UnwrittenLoadFinderTests
{
    // Read through its address meanwhile, and written before the load and after the call.
    [Fact]
    public void AVariableThatIsOnlyReadMeanwhileKeepsItsValue()
    {
        var code = new CilBuilder().Address(0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair))
            .Load(0).Address(0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)).Op(CilOperation.Pop).Chosen().Call(Take)
            .Load(1).Local(CilOperation.StoreLocal, 0).Return();

        Assert.Contains(2, Find(code));
    }

    [Fact]
    public void AVariableWrittenMeanwhileDoesNot()
    {
        Assert.DoesNotContain(0, Find(new CilBuilder().Load(0).Load(1).Local(CilOperation.StoreLocal, 0).Constant(1).Call(Take).Return()));
        Assert.DoesNotContain(0, Find(new CilBuilder().Argument(0).Load(1).Local(CilOperation.StoreArgument, 0).Constant(1).Call(Take).Return()));
        Assert.DoesNotContain(0, Find(new CilBuilder().Load(0).Address(0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair)).Constant(1).Call(Take).Return()));
        Assert.DoesNotContain(0, Find(new CilBuilder().Load(0).Address(0).Load(1).Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair)).Constant(1).Call(Take).Return()));
    }

    // An argument and a local of the same number are two variables.
    [Fact]
    public void AnotherVariablesWriteChangesNothing()
    {
        Assert.Contains(0, Find(new CilBuilder().Load(0).Load(1).Local(CilOperation.StoreArgument, 0).Constant(1).Call(Take).Return()));
        Assert.Contains(0, Find(new CilBuilder().Load(0).Address(1).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair)).Constant(1).Call(Take).Return()));
    }

    // Passed to a call, and on the stack where two paths meet with another address.
    [Fact]
    public void AVariableWhoseAddressGoesElsewhereMayChangeAnyTime()
    {
        Assert.DoesNotContain(2, Find(new CilBuilder().Address(0).Call(Change).Load(0).Constant(1).Call(Take).Return()));
        Assert.DoesNotContain(8, Find(new CilBuilder().Argument(1).Branch(CilOperation.BranchIfTrue, "other").Address(0).Branch(CilOperation.Branch, "end")
            .Label("other").Address(1).Op(CilOperation.Nop).Label("end").Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair))
            .Op(CilOperation.Nop).Load(0).Constant(1).Call(Take).Return()));
    }

    [Fact]
    public void TheBodyIsRequired() => Assert.Throws<ArgumentNullException>(() => new UnwrittenLoadFinder().Find(null!));

    private static ImmutableHashSet<int> Find(CilBuilder code) => new UnwrittenLoadFinder().Find(Read(code));
}
