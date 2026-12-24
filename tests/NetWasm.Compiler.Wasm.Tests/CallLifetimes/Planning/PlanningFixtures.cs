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

// A loop of one local between two straight blocks: 0 const; 1 stloc.0; 2 ldarg.0; 3 brfalse 10; 4 ldloc.0; 5 const;
// 6 add; 7 stloc.0; 8 ldarg.0; 9 brtrue 4; 10 call; 11 ldloc.0; 12 ret. Block 0 is 0 to 3, block 1 (the loop) 4 to 9 and
// block 2 10 to 12; block 0 goes to 1 and 2, block 1 to itself and 2.
internal static class PlanningFixtures
{
    private static readonly AssemblyIdentity Assembly = new("floating-lifetime-tests");

    public static MethodDefinitionModel Definition(CliValueKind kind) =>
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Body", true, MethodSignatureModel.Create(kind, CliValueKind.I4), 1);

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static StructuredMethodHeader Header(CliValueKind[] locals, params CilInstruction[] instructions) =>
        HeaderOf(new CilMethodBody(Definition(CliValueKind.F8), 2, [.. locals], [.. instructions]));

    public static StructuredMethodHeader HeaderOf(CilMethodBody body) =>
        new(body.Method, null, body.MaxStack, body.Locals, body.LocalSignatureTypes, body.Instructions);

    public static CilOperation Constant(CliValueKind kind) => kind switch
    {
        CliValueKind.F4 => CilOperation.LoadFloat32,
        CliValueKind.F8 => CilOperation.LoadFloat64,
        _ => CilOperation.LoadInt64,
    };

    public static StructuredMethodHeader LoopHeader(CliValueKind kind) => HeaderOf(LoopBodyOf(kind));

    public static CilMethodBody LoopBodyOf(CliValueKind kind)
    {
        var constant = Constant(kind);
        CilInstruction[] instructions =
        [
            At(0, constant), At(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            At(2, CilOperation.LoadArgument, new CilOperand.Index(0)), At(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(10)),
            At(4, CilOperation.LoadLocal, new CilOperand.Index(0)), At(5, constant), At(6, CilOperation.Add),
            At(7, CilOperation.StoreLocal, new CilOperand.Index(0)),
            At(8, CilOperation.LoadArgument, new CilOperand.Index(0)), At(9, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            At(10, CilOperation.Call), At(11, CilOperation.LoadLocal, new CilOperand.Index(0)), At(12, CilOperation.Return),
        ];
        return new(Definition(kind), 2, [kind], [.. instructions]);
    }

    public static ControlFlowGraph LoopGraph(CliValueKind kind = CliValueKind.F8) =>
        new ControlFlowGraphBuilderFactory().Create().Build(LoopBodyOf(kind));

    public static LoopedBody LoopBody(CliValueKind kind = CliValueKind.F8) => new(LoopGraph(kind), [1]);

    public static StructuredMethod Method(StructuredMethodHeader header) =>
        new(header, new(0), ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
            StructuredSequence.Empty, [], ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
}
