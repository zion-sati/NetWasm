// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal sealed class DirectConstrainedEditBuilder : IConstrainedEditBuilder
{
    public ConstrainedCallEdit Build(ResolvedConstrainedCall call)
    {
        var site = call.Site;
        // A value type's own instance method takes the managed pointer the
        // prefix receives, as a call through the address does, so only an
        // inherited or default implementation still needs the prefix. An
        // enum declares no methods, so its calls keep it.
        var dropsPrefix = site.Call.Operation is CilOperation.Call or CilOperation.LoadFunction ||
            call.DirectOperation == CilOperation.Call && site.ConcreteType.IsValueType &&
            !site.Implementation.IsStatic && site.Implementation.DeclaringType == site.ConcreteType.Key;
        return new ConstrainedCallEdit(
            dropsPrefix,
            site.Call with
            {
                Operation = call.DirectOperation,
                Operand = new CilOperand.MethodInstance(call.Target),
            },
            null);
    }
}
