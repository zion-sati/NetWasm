// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal sealed class ReferenceImplementationBoxEditBuilder : IConstrainedEditBuilder
{
    public ConstrainedCallEdit Build(ResolvedConstrainedCall call) =>
        new(
            false,
            call.Site.Call with
            {
                Operation = CilOperation.Call,
                Operand = new CilOperand.MethodInstance(call.Target),
            },
            new BoxedConstrainedCall(call.Site.Index - 1, call.Site.ConstrainedType, call.Target.Signature.ParameterSignatureTypes));
}
