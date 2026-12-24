// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncHandlerSkipEmitter : IRuntimeAsyncHandlerSkipEmitter
{
    // A catch rethrows; a filter does not match, without running its own code, at its endfilter; a finally or fault
    // handler ends.
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncHandlerSkip skip, CilBodyLocal suspending)
    {
        var handler = new CilBodyLabel();
        return
        [
            Load(suspending),
            Branch(CilOperation.BranchIfFalse, handler),
            .. skip.Kind switch
            {
                CilExceptionRegionKind.Catch => new[] { Op(CilOperation.Pop), Op(CilOperation.Rethrow) },
                CilExceptionRegionKind.Filter =>
                [
                    Op(CilOperation.Pop),
                    Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                    Branch(CilOperation.Branch, skip.FilterEnd!),
                ],
                _ => [Op(CilOperation.EndFinally)],
            },
            Mark(handler),
        ];
    }
}
