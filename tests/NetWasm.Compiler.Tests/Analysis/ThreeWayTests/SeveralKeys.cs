// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

// Bodies that compare arguments 0 and 1, keep the result in local 0 and break ties by argument 2, and what a rule makes of
// them, run on every triple of edge values.
internal static class SeveralKeys
{
    internal static readonly ImmutableArray<CliValueKind> Locals = [CliValueKind.I4, CliValueKind.I4];

    internal static readonly CilOperation[] Branches =
    [
        CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanOrEqualSigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanOrEqualSigned,
        CilOperation.BranchIfGreaterThanUnsigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanUnsigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
    ];

    private static readonly int[] Values = [int.MinValue, -2, -1, 0, 1, 2, int.MaxValue];

    internal static IControlFlowGraphBuilder Graphs { get; } = new ControlFlowGraphBuilderFactory().Create();

    internal static ITypedStackValidator Stacks { get; } = CreateStacks();

    // What Int32.CompareTo leaves for two arguments.
    internal static IntegerCode Compare(this IntegerCode code, int first, int second) =>
        code.Ld(-1).Ld(1).Ld(0).Arg(first).Arg(second).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)
            .Arg(first).Arg(second).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select);

    // The test's two ways: 1 past it, 2 where it branches.
    internal static CilMethodBody Ends(this IntegerCode code) =>
        code.Ld(1).Op(CilOperation.Return).Label("taken").Ld(2).Op(CilOperation.Return).Body(Locals);

    internal static CilMethodBody AssertEquivalent(IMethodRewriteRule rule, CilMethodBody body, string context = "")
    {
        IntegerCode.Validate(body);
        var result = rule.Rewrite(body);
        Assert.False(ReferenceEquals(body, result), context);
        IntegerCode.Validate(result);
        foreach (var a in Values)
        {
            foreach (var b in Values)
            {
                foreach (var c in Values)
                {
                    Assert.True(IntegerCode.Run(body, a, b, c) == IntegerCode.Run(result, a, b, c), $"{context} ({a}, {b}, {c})");
                }
            }
        }
        return result;
    }

    internal static int Count(this CilMethodBody body, CilOperation operation) =>
        body.Instructions.Count(instruction => instruction.Operation == operation);

    private static ITypedStackValidator CreateStacks()
    {
        var program = new IntegerCode.EmptyProgram();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }
}
