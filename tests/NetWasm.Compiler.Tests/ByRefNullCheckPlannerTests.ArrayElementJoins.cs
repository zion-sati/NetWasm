// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An array element's address across block edges: a bound proves only values the block itself reads after the bound began,
// and only where every path to the access keeps it.
public sealed partial class ByRefNullCheckPlannerTests
{
    // The data reference and the index are read before the branch and carried past it on the stack: the index is read
    // before its slot is stored and the slot is bounded only after the store, so the carried value is the old one.
    // Read after the branch instead, both are proven.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ValuesCarriedPastTheBranchProveNothing(bool readBeforeBranch, bool proven)
    {
        List<(CilOperation, CilOperand, ImmutableArray<CliValueKind>)> body = [];
        if (readBeforeBranch)
        {
            // 0 ldarg.0; 1 call GetArrayDataReference; 2 ldarg.1; 3 ldarg.2; 4 starg.1
            body.Add((CilOperation.LoadArgument, Index(0), []));
            body.Add((CilOperation.Call, new CilOperand.MethodInstance(DataReferenceInt32), [Reference]));
            body.Add((CilOperation.LoadArgument, Index(1), [Address]));
            body.Add((CilOperation.LoadArgument, Index(2), [Address, Integer]));
            body.Add((CilOperation.StoreArgument, Index(1), [Address, Integer, Integer]));
        }
        ImmutableArray<CliValueKind> carried = readBeforeBranch ? [Address, Integer] : [];
        // ldarg.1; ldarg.0; ldlen; conv.i4; bge.un past the write
        body.Add((CilOperation.LoadArgument, Index(1), carried));
        body.Add((CilOperation.LoadArgument, Index(0), [.. carried, Integer]));
        body.Add((CilOperation.LoadArrayLength, None, [.. carried, Integer, Reference]));
        body.Add((CilOperation.ConvertInt32, None, [.. carried, Integer, Native]));
        var branch = body.Count;
        body.Add((CilOperation.BranchIfGreaterThanOrEqualUnsigned, None, [.. carried, Integer, Integer]));
        if (!readBeforeBranch)
        {
            body.Add((CilOperation.LoadArgument, Index(0), []));
            body.Add((CilOperation.Call, new CilOperand.MethodInstance(DataReferenceInt32), [Reference]));
            body.Add((CilOperation.LoadArgument, Index(1), [Address]));
        }
        body.Add((CilOperation.Call, new CilOperand.MethodInstance(AddInt32), [Address, Integer]));
        body.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(1), [Address]));
        body.Add((CilOperation.StoreObject, Value, [Address, Integer]));
        var write = body.Count - 1;
        body.Add((CilOperation.Return, None, []));
        // Past the write: drop what the branch left.
        var past = body.Count;
        if (readBeforeBranch)
        {
            body.Add((CilOperation.Pop, None, [Address, Integer]));
            body.Add((CilOperation.Pop, None, [Address]));
        }
        body.Add((CilOperation.Return, None, []));
        body[branch] = (CilOperation.BranchIfGreaterThanOrEqualUnsigned, new CilOperand.BranchTarget(past), [.. carried, Integer, Integer]);

        var plan = Plan(Flow([.. body.Select(static entry => (entry.Item1, entry.Item2))], [.. body.Select(static entry => entry.Item3)]));

        Assert.Equal(proven, plan.Contains(write));
    }

    // A try whose in-bounds edge leaves to the access, and a catch that leaves there too: the catch's path has no bound,
    // so the access keeps its check. A catch that rethrows does not reach it, and the access is proven.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ACatchThatLeavesToTheAccessEndsTheBound(bool catchLeaves, bool proven)
    {
        (CilOperation, CilOperand)[] code =
        [
            // try { 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 6; 5 leave 9; 6 leave 15 }
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadArgument, Index(0)), (CilOperation.LoadArrayLength, None),
            (CilOperation.ConvertInt32, None), (CilOperation.BranchIfGreaterThanOrEqualUnsigned, new CilOperand.BranchTarget(6)),
            (CilOperation.Leave, new CilOperand.BranchTarget(9)), (CilOperation.Leave, new CilOperand.BranchTarget(15)),
            // catch { 7 pop; 8 leave 9 or rethrow }
            (CilOperation.Pop, None), catchLeaves ? (CilOperation.Leave, new CilOperand.BranchTarget(9)) : (CilOperation.Rethrow, None),
            // 9 ldarg.0; 10 call GetArrayDataReference; 11 ldarg.1; 12 call Add; 13 ldc.i4 1; 14 stobj; 15 ret
            (CilOperation.LoadArgument, Index(0)), (CilOperation.Call, new CilOperand.MethodInstance(DataReferenceInt32)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.Call, new CilOperand.MethodInstance(AddInt32)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.StoreObject, Value), (CilOperation.Return, None),
        ];
        ImmutableArray<CliValueKind>[] stacks =
        [
            [], [Integer], [Integer, Reference], [Integer, Native], [Integer, Integer], [], [],
            [Reference], [],
            [], [Reference], [Address], [Address, Integer], [Address], [Address, Integer], [],
        ];

        var plan = Plan(Flow(code, stacks,
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 7, 7, 2, new EntityKey(Assembly, 0x02000002), null)]));

        Assert.Equal(proven, plan.Contains(14));
    }

    // A loop whose body writes the element: a back edge that stores the array's slot ends the bound at the loop's head,
    // so the write keeps its check; one that stores neither slot keeps the bound around the loop.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ABackEdgeThatStoresTheArrayEndsTheBound(bool arrayStoredInLoop, bool proven)
    {
        (CilOperation, CilOperand)[] code =
        [
            // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 15
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadArgument, Index(0)), (CilOperation.LoadArrayLength, None),
            (CilOperation.ConvertInt32, None), (CilOperation.BranchIfGreaterThanOrEqualUnsigned, new CilOperand.BranchTarget(15)),
            // loop: 5 ldarg.0; 6 call GetArrayDataReference; 7 ldarg.1; 8 call Add; 9 ldc.i4 1; 10 stobj
            (CilOperation.LoadArgument, Index(0)), (CilOperation.Call, new CilOperand.MethodInstance(DataReferenceInt32)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.Call, new CilOperand.MethodInstance(AddInt32)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.StoreObject, Value),
            // 11 ldarg.2; 12 starg.0 or pop; 13 ldarg.3; 14 brtrue 5; 15 ret
            (CilOperation.LoadArgument, Index(2)), arrayStoredInLoop ? (CilOperation.StoreArgument, Index(0)) : (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(3)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            (CilOperation.Return, None),
        ];
        ImmutableArray<CliValueKind>[] stacks =
        [
            [], [Integer], [Integer, Reference], [Integer, Native], [Integer, Integer],
            [], [Reference], [Address], [Address, Integer], [Address], [Address, Integer],
            [], [Reference], [], [Integer], [],
        ];

        var plan = Plan(Flow(code, stacks));

        Assert.Equal(proven, plan.Contains(10));
    }
}
