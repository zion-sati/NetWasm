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

// Walking an instruction forward: a store in a loop makes the candidate one whose value comes from a loop, a store
// anywhere else ends that, and nothing else matters.
public sealed class LocalOriginTransferTests
{
    private readonly LocalOriginTransfer _transfer = new();
    private readonly ImmutableHashSet<int> _candidates = [0, 2];

    [Fact]
    public void AStoreOfACandidateInALoopMakesItAnOrigin()
    {
        var origins = new HashSet<int> { 2 };

        _transfer.Transfer(At(0, CilOperation.StoreLocal, new CilOperand.Index(0)), _candidates, origins, inLoop: true);

        Assert.Equal([0, 2], origins.Order());
    }

    [Fact]
    public void AStoreOfACandidateOutsideALoopEndsItsOrigin()
    {
        var origins = new HashSet<int> { 0, 2 };

        _transfer.Transfer(At(0, CilOperation.StoreLocal, new CilOperand.Index(0)), _candidates, origins, inLoop: false);

        Assert.Equal([2], origins);
    }

    [Fact]
    public void AStoreOfANonCandidateInALoopIsNoOrigin()
    {
        var origins = new HashSet<int> { 1 };

        _transfer.Transfer(At(0, CilOperation.StoreLocal, new CilOperand.Index(1)), _candidates, origins, inLoop: true);

        Assert.Empty(origins);
    }

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.Add)]
    public void AnyOtherInstructionLeavesTheSetAlone(CilOperation operation)
    {
        var origins = new HashSet<int> { 0 };

        _transfer.Transfer(At(0, operation, operation == CilOperation.Add ? null : new CilOperand.Index(0)), _candidates, origins, inLoop: true);

        Assert.Equal([0], origins);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var instruction = At(0, CilOperation.Add);

        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(null!, _candidates, [], true));
        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(instruction, null!, [], true));
        Assert.Throws<ArgumentNullException>(() => _transfer.Transfer(instruction, _candidates, null!, true));
    }
}
