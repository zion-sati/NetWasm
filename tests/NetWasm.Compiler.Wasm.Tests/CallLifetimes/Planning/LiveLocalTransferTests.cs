// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;
using static NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning.PlanningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning;

// Walking an instruction backward: a load of a candidate makes it live, a store of it ends its life, and nothing else matters.
public sealed class LiveLocalTransferTests
{
    private readonly LiveLocalTransfer _transfer = new();
    private readonly ImmutableHashSet<int> _candidates = [0, 2];

    [Fact]
    public void ALoadOfACandidateMakesItLive()
    {
        var live = new HashSet<int> { 2 };

        _transfer.Transfer(At(0, CilOperation.LoadLocal, new CilOperand.Index(0)), _candidates, live);

        Assert.Equal([0, 2], live.Order());
    }

    [Fact]
    public void AStoreOfACandidateEndsItsLife()
    {
        var live = new HashSet<int> { 0, 2 };

        _transfer.Transfer(At(0, CilOperation.StoreLocal, new CilOperand.Index(2)), _candidates, live);

        Assert.Equal([0], live);
    }

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.StoreLocal)]
    public void AnAccessOfAnotherLocalLeavesTheSetAlone(CilOperation operation)
    {
        var live = new HashSet<int> { 0 };

        _transfer.Transfer(At(0, operation, new CilOperand.Index(1)), _candidates, live);

        Assert.Equal([0], live);
    }

    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.LoadArgument)]
    public void AnyOtherInstructionLeavesTheSetAlone(CilOperation operation)
    {
        var live = new HashSet<int> { 0 };

        _transfer.Transfer(At(0, operation, operation == CilOperation.Add ? null : new CilOperand.Index(2)), _candidates, live);

        Assert.Equal([0], live);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var instruction = At(0, CilOperation.Add);

        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(null!, _candidates, []));
        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(instruction, null!, []));
        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(instruction, _candidates, null!));
    }
}
