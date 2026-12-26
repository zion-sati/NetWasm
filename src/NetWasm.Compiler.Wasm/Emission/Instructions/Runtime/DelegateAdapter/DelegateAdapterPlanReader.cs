// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;

internal sealed class DelegateAdapterPlanReader : IDelegateAdapterPlanReader
{
    public ObjectArrayDelegateAdapterPlan Read(RuntimeIntrinsicEmissionRequest request)
    {
        if (!request.Instruction.Target.MethodPlans.ObjectArrayDelegateAdapters.TryGetValue(
                request.Method.CanonicalName,
                out var plan))
        {
            throw RuntimeContract(
                $"delegate adapter factory '{request.Method.CanonicalName}' has no plan");
        }
        if (!StringComparer.Ordinal.Equals(
                plan.Factory.CanonicalName,
                request.Method.CanonicalName) ||
            request.Method.Signature.ParameterTypes.AsSpan().SequenceEqual(
                [CliValueKind.ManagedReference]) is false ||
            (plan.IsSupported &&
                request.Method.Signature.ReturnType !=
                    CliValueKind.ManagedReference))
        {
            throw RuntimeContract(
                $"delegate adapter plan '{request.Method.CanonicalName}' contradicts " +
                "the runtime factory signature");
        }
        return plan;
    }

    private static CompilerException RuntimeContract(string message) => new(
        new CompilerDiagnostic(DiagnosticCode.RuntimeContract, message));
}
