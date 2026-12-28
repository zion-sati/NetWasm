// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal sealed class ArrayMethodResolver(
    ISignatureTypeComparer signatureTypes,
    IMetadataStackTypeResolver stackTypes) : IRuntimeProvidedMethodResolver
{
    private readonly IMetadataStackTypeResolver _stackTypes = stackTypes ??
        throw new ArgumentNullException(nameof(stackTypes));
    private readonly ISignatureTypeComparer _signatureTypes = signatureTypes ??
        throw new ArgumentNullException(nameof(signatureTypes));

    public MethodInstanceModel? Resolve(RuntimeProvidedMethodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.DeclaringType.Shape != CliTypeShape.Array)
        {
            return null;
        }

        var elementType = request.DeclaringType.ElementType!;
        if (!request.IsInstance || !HasValidSignature(request, elementType))
        {
            throw Unsupported(request);
        }

        // An access stacks its element as any value of the element's type is stacked: an enum, wherever it is declared, as its
        // underlying integer. The array's own type says so too, since the access is lowered by it.
        var signature = _stackTypes.Resolve(request.Signature);
        var array = CliTypeIdentity.Array(_stackTypes.Resolve(elementType), request.DeclaringType.ArrayRank);
        var definition = new MethodDefinitionModel(
            new EntityKey(request.SourceAssembly, request.MethodToken),
            new EntityKey(request.SourceAssembly, request.DeclaringTypeToken),
            request.Name,
            IsStatic: false,
            signature,
            RelativeVirtualAddress: 0);
        return new MethodInstanceModel(definition, array, [], signature);
    }

    private bool HasValidSignature(
        RuntimeProvidedMethodRequest request,
        CliTypeIdentity elementType)
    {
        var signature = request.Signature;
        var rank = request.DeclaringType.ArrayRank;
        var indexCount = request.Name == "Set" ? rank : signature.ParameterSignatureTypes.Length;
        if ((indexCount != rank &&
             (request.Name != ".ctor" || indexCount != checked(rank * 2))) ||
            signature.ParameterSignatureTypes.Take(indexCount).Any(type =>
                !_signatureTypes.Compare(type, CliTypeIdentity.Primitive("i4", CliValueKind.I4))))
        {
            return false;
        }

        return request.Name switch
        {
            ".ctor" => signature.ReturnType == CliValueKind.Void,
            "Get" => _signatureTypes.Compare(signature.ReturnSignatureType, elementType),
            "Address" =>
                signature.ReturnSignatureType.Shape == CliTypeShape.ManagedByReference &&
                _signatureTypes.Compare(signature.ReturnSignatureType.ElementType!, elementType),
            "Set" => signature.ParameterSignatureTypes.Length == rank + 1 &&
                _signatureTypes.Compare(signature.ParameterSignatureTypes[rank], elementType) &&
                signature.ReturnType == CliValueKind.Void,
            _ => false,
        };
    }

    private static CompilerException Unsupported(RuntimeProvidedMethodRequest request) => new(
        new CompilerDiagnostic(
            DiagnosticCode.UnsupportedMetadata,
            $"runtime-provided array member '{request.DeclaringType}::{request.Name}' " +
            "has an unsupported signature",
            request.MethodDisplayName,
            request.IlOffset));
}
