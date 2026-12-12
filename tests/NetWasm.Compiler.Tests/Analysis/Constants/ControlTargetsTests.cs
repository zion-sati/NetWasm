// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// Control reaches a branch's target and each entry of a protected region (its try, its handler and its filter) other
// than by falling through.
public sealed class ControlTargetsTests
{
    private static readonly AssemblyIdentity Fixture = new("ControlTargets");

    [Fact]
    public void BranchTargetsAndEveryRegionEntryAreTargets()
    {
        // try { if (input != 0) nop; } filter { pop; ldc.i4.1; endfilter } handler { pop; } return;
        CilInstruction[] instructions =
        [
            I(0, CilOperation.Nop),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(7, CilOperation.EndFilter),
            I(8, CilOperation.Pop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(10, CilOperation.Return),
        ];
        var definition = new MethodDefinitionModel(new(Fixture, 0x06000001), new(Fixture, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4), 1);
        var body = new CilMethodBody(definition, 2, [], [.. instructions])
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Filter, 1, 4, 8, 2, null, 5)],
        };

        Assert.Equal([1, 4, 5, 8, 10], ControlTargets.Of(body).Order());
    }
}
