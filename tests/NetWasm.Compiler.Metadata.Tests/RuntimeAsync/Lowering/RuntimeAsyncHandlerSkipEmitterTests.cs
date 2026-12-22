// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncHandlerSkipEmitterTests
{
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, new[] { "Pop", "Rethrow" })]
    [InlineData(CilExceptionRegionKind.Filter, new[] { "Pop", "LoadInt32 0", "Branch end" })]
    [InlineData(CilExceptionRegionKind.Finally, new[] { "EndFinally" })]
    [InlineData(CilExceptionRegionKind.Fault, new[] { "EndFinally" })]
    public void LeavesAHandlerWhileASuspensionIsBeingBuilt(CilExceptionRegionKind kind, string[] leaves)
    {
        var suspending = new CilBodyLocal(Integer);
        var end = new CilBodyLabel();

        var elements = new RuntimeAsyncHandlerSkipEmitter()
            .Emit(new(kind, kind == CilExceptionRegionKind.Filter ? end : null), suspending);

        Assert.Equal(["LoadLocal suspending", "BranchIfFalse #1", .. leaves, "Mark #1"],
            Text(elements, (suspending, "suspending"), (end, "end")));
    }
}
