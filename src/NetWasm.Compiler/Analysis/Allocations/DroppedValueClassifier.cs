// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations;

// The instructions whose result nothing needs: a push of a constant, a local, an argument or a copy, and the allocation of an
// object that no finalizer could observe and whose constructor is pure.
internal sealed class DroppedValueClassifier(
    ICalledMethodResolver calledMethods,
    IFinalizerResolver finalizers,
    IPureConstructorClassifier pureConstructors) : IDroppedValueClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFinalizerResolver _finalizers = finalizers ?? throw new ArgumentNullException(nameof(finalizers));
    private readonly IPureConstructorClassifier _pureConstructors =
        pureConstructors ?? throw new ArgumentNullException(nameof(pureConstructors));
    private readonly object _finalizerLock = new();

    public int? Classify(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadInt64 or
            CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull or CilOperation.Duplicate => 0,
        CilOperation.NewObject when _calledMethods.Resolve(instruction) is { DeclaringType.IsValueType: false } constructor &&
            constructor.Signature.ParameterTypes.Length <= 2 && !Finalizable(constructor.DeclaringType) &&
            _pureConstructors.Classify(constructor) => constructor.Signature.ParameterTypes.Length,
        _ => null,
    };

    private bool Finalizable(CliTypeIdentity type)
    {
        lock (_finalizerLock)
        {
            return _finalizers.Resolve(type) is not null;
        }
    }
}
