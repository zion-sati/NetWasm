// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.Tests;

using static LoweringFixtures;

public sealed class PrecedingCodeReaderTests
{
    // What an edit elsewhere in the method moves, an offset, does not tell two pieces of code apart, nor does an instruction that only fills or lays out code.
    [Fact]
    public void ReadsTheLastInstructionsWithoutTheirOffsets()
    {
        var method = Method("Load");
        var field = Field("_value", Integer);
        var body = Body(
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.LoadField, new CilOperand.FieldInstance(field)),
            (CilOperation.Box, new CilOperand.TypeIdentity(Integer)),
            (CilOperation.Nop, null),
            (CilOperation.Call, new CilOperand.MethodInstance(method)),
            (CilOperation.Branch, new CilOperand.BranchTarget(0)),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)));

        Assert.Equal("", new PrecedingCodeReader().Read(body, 0));
        Assert.Equal($"LoadInt32 {new CilOperand.ConstantI4(1)}", new PrecedingCodeReader().Read(body, 1));
        Assert.Equal($"LoadField {field.CanonicalName}; Box {Integer.CanonicalName}; Call {method.CanonicalName}", new PrecedingCodeReader().Read(body, 5));
        Assert.Equal($"Box {Integer.CanonicalName}; Call {method.CanonicalName}; BranchIfTrue ", new PrecedingCodeReader().Read(body, 7));
    }

    [Fact]
    public void RequiresABodyAndAnIndex()
    {
        Assert.Throws<ArgumentNullException>(() => new PrecedingCodeReader().Read(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PrecedingCodeReader().Read(Body(), -1));
    }
}
