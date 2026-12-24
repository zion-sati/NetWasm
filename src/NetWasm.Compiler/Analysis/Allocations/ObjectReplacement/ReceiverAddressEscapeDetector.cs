// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// An address outlives the call it is passed to only in what the method returns, a by-reference or a ref struct holding
// one, or in a ref struct of the caller's that it is given a reference to.
internal sealed class ReceiverAddressEscapeDetector(ITypeDefinitionResolver typeDefinitions) : IReceiverAddressEscapeDetector
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Detect(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.Signature.ReturnSignatureType is { StackKind: CliValueKind.ManagedAddress } ||
            HoldsAddresses(method.Signature.ReturnSignatureType) ||
            method.Signature.ParameterSignatureTypes.Any(parameter =>
                parameter is { StackKind: CliValueKind.ManagedAddress, ElementType: { } target } && HoldsAddresses(target));
    }

    private bool HoldsAddresses(CliTypeIdentity type) =>
        type.IsValueType && type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _typeDefinitions.ResolveTypeIdentity(type).IsByRefLike;
}
