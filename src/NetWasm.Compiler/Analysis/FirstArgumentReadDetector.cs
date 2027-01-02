// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class FirstArgumentReadDetector(ICalleeMethodBodyReader bodies) : IFirstArgumentReadDetector
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public bool Reads(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return !_bodies.TryReadMethodBody(method, out var body) ||
            body.Instructions.Any(static instruction =>
                instruction is
                {
                    Operation: CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.StoreArgument,
                    Operand: CilOperand.Index { Value: 0 },
                });
    }
}
