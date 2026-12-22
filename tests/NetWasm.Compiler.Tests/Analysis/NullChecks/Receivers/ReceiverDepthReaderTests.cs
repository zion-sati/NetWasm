// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class ReceiverDepthReaderTests
{
    private static int Read(CilOperation operation, MethodInstanceModel? callee = null) =>
        new ReceiverDepthReader(new Calls()).Read(At(0, operation,
            callee is null ? null : new CilOperand.MethodInstance(callee)));

    [Fact]
    public void ReadsTheObjectOfAFieldAccess()
    {
        Assert.Equal(1, Read(CilOperation.LoadField));
        Assert.Equal(1, Read(CilOperation.LoadFieldAddress));
        Assert.Equal(2, Read(CilOperation.StoreField));
    }

    [Fact]
    public void ReadsTheReceiverOfAnInstanceCall()
    {
        var set = Method(Box, parameters: [CliValueKind.I4]);

        Assert.Equal(2, Read(CilOperation.CallVirtual, set));
        Assert.Equal(2, Read(CilOperation.Call, set));
    }

    [Fact]
    public void ReadsNoObjectElsewhere()
    {
        Assert.Equal(0, Read(CilOperation.CallVirtual, Method(Box, isStatic: true)));
        Assert.Equal(0, Read(CilOperation.Call, Method(Box, isStatic: true)));
        Assert.Equal(0, Read(CilOperation.Call, Method(Pair)));
        Assert.Equal(0, Read(CilOperation.CallVirtual));
        Assert.Equal(0, Read(CilOperation.Call));
        Assert.Equal(0, Read(CilOperation.Add));
    }

    [Fact]
    public void RequiresTheCallResolver() => Assert.Throws<ArgumentNullException>(() => new ReceiverDepthReader(null!));

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }
}
