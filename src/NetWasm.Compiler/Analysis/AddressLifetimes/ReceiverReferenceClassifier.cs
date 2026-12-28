// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// A reference is never in an object, so a call leaves one in what it returns, or in a ref struct it was given the address of:
// `ref int First()`, `Span<int> All()`, `void All(out Span<int> all)`. The types are the instance's, where a type parameter
// may be a ref struct.
internal sealed class ReceiverReferenceClassifier(IAddressCarrierClassifier carriers) : IReceiverReferenceClassifier
{
    private readonly IAddressCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));

    public bool HandsOut(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _carriers.Carries(method.Signature.ReturnSignatureType) ||
            method.Signature.ParameterSignatureTypes.Any(type =>
                type.Unmodified() is { Shape: CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer, ElementType: { } target } && _carriers.Carries(target));
    }
}
