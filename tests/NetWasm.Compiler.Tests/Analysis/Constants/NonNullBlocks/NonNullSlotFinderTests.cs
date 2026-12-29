// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.Constants.NonNullBlocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.Constants.NonNullTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants.NonNullBlocks;

public sealed class NonNullSlotFinderTests
{
    private readonly NonNullSlotFinder _finder = new();

    private static CilMethodBody Body((CilOperation Operation, int Index)[] code, CilExceptionRegion[]? regions = null,
        int[]? nonNull = null) => new(Method(1).Definition, 8, [],
        [.. code.Select(static (instruction, offset) =>
            new CilInstruction(offset, offset + 1, instruction.Operation, new CilOperand.Index(instruction.Index)))])
        {
            ExceptionRegions = [.. regions ?? []],
            NonNullArguments = [.. nonNull ?? []],
        };

    [Fact]
    public void ALocalWhoseAddressIsTakenIsNotFollowed()
    {
        var slots = _finder.Find(Body([(CilOperation.LoadLocalAddress, 1), (CilOperation.StoreLocal, 0), (CilOperation.LoadLocal, 2)]));

        Assert.Equal([1], slots.Unfollowed.Order().ToArray());
    }

    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, new[] { 2, 4 })]
    [InlineData(CilExceptionRegionKind.Fault, new[] { 2, 4 })]
    [InlineData(CilExceptionRegionKind.Catch, new[] { 4 })]
    public void ALocalAFinallyOrFaultHandlerStoresIsNotFollowed(CilExceptionRegionKind kind, int[] unfollowed)
    {
        // The handler holds the second and third instructions.
        var slots = _finder.Find(Body(
            [(CilOperation.StoreLocal, 1), (CilOperation.StoreLocal, 2), (CilOperation.LoadLocal, 3), (CilOperation.StoreLocal, 3),
                (CilOperation.LoadLocalAddress, 4)],
            [new CilExceptionRegion(kind, 0, 1, 1, 2, null, null)]));

        Assert.Equal(unfollowed, slots.Unfollowed.Order().ToArray());
    }

    // The arguments are numbered after the two locals.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, new[] { 3, 5 })]
    [InlineData(CilExceptionRegionKind.Catch, new[] { 5 })]
    public void AnArgumentIsNotFollowedWhereALocalWouldNotBe(CilExceptionRegionKind kind, int[] unfollowed)
    {
        var body = Body(
            [(CilOperation.StoreArgument, 0), (CilOperation.StoreArgument, 1), (CilOperation.LoadArgument, 2), (CilOperation.LoadArgumentAddress, 3)],
            [new CilExceptionRegion(kind, 0, 1, 1, 2, null, null)]) with
        { Locals = [CliValueKind.ManagedReference, CliValueKind.ManagedReference] };

        Assert.Equal(unfollowed, _finder.Find(body).Unfollowed.Order().ToArray());
        Assert.Equal([5], _finder.Find(body with { ExceptionRegions = [] }).Unfollowed.Order().ToArray());
    }

    [Fact]
    public void AnArgumentNoCallerPassesNullStaysSoUnlessTheBodyStoresOrAddressesIt()
    {
        var slots = _finder.Find(Body(
            [(CilOperation.StoreArgument, 1), (CilOperation.LoadArgumentAddress, 2), (CilOperation.LoadArgument, 0)],
            nonNull: [0, 1, 2]));

        Assert.Equal([0], slots.NonNullArguments.Order().ToArray());
        Assert.Empty(_finder.Find(Body([(CilOperation.StoreArgument, 0)])).NonNullArguments);
    }
}
