// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Of a class without a finalizer, which would see the object.
internal sealed class ReplaceableClassReader(
    ICalledMethodResolver calledMethods,
    IFinalizerResolver finalizers) : IReplaceableClassReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFinalizerResolver _finalizers = finalizers ?? throw new ArgumentNullException(nameof(finalizers));
    private readonly object _finalizerLock = new();

    public MethodInstanceModel? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation == CilOperation.NewObject &&
            _calledMethods.Resolve(instruction) is
            {
                DeclaringType: { IsValueType: false, ContainsGenericParameters: false } type,
            } constructor &&
            type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
            !constructor.Signature.ParameterSignatureTypes.Any(static parameter => parameter.ContainsGenericParameters) &&
            !Finalizable(type)
                ? constructor
                : null;
    }

    // Methods are optimized side by side, and the resolver keeps what it resolved.
    private bool Finalizable(CliTypeIdentity type)
    {
        lock (_finalizerLock)
        {
            return _finalizers.Resolve(type) is not null;
        }
    }
}
