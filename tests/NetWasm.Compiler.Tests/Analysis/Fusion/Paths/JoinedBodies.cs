// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

// Bodies where a new object meets a null: the object is made at 4 and the paths join after it.
internal static class JoinedBodies
{
    internal static CilBuilder Null() => new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "new")
        .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join").Label("new");

    internal static CilBuilder Joined() => Null().Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Label("join");

    internal static ValidatedControlFlowGraph Validated(CilMethodBody body) =>
        ValidatedStacks.Create().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
}
