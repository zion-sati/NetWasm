// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncAwaits;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncMethodReader : IRuntimeAsyncMethodReader
{
    private readonly IRuntimeAsyncOwnerResolver _owners;
    private readonly IRuntimeAsyncResumerResolver _resumers;
    private readonly IMetadataStackTypeResolver _stackTypes;
    private readonly IRuntimeAsyncRejectionBuilder _rejections;

    public RuntimeAsyncMethodReader(
        IRuntimeAsyncOwnerResolver owners,
        IRuntimeAsyncResumerResolver resumers,
        IMetadataStackTypeResolver stackTypes,
        IRuntimeAsyncRejectionBuilder rejections)
    {
        _owners = owners ?? throw new ArgumentNullException(nameof(owners));
        _resumers = resumers ?? throw new ArgumentNullException(nameof(resumers));
        _stackTypes = stackTypes ?? throw new ArgumentNullException(nameof(stackTypes));
        _rejections = rejections ?? throw new ArgumentNullException(nameof(rejections));
    }

    public RuntimeAsyncMethod Read(MethodInstanceModel method)
    {
        var lowered = method.Definition.RuntimeAsyncBodyOf is null ? method : _owners.Resolve(method);
        var returnType = method.Signature.ReturnSignatureType;
        var (shape, result) = Shape(returnType) ?? throw _rejections.Build(lowered, "returns neither a Task nor a ValueTask");
        // The result type as a stack type: an enum from another assembly is its underlying integer, as the value the
        // method returns is, where the return type's argument names it as a value type.
        if (result is not null) result = _stackTypes.Resolve(result);
        var parameters = lowered.Signature.ParameterSignatureTypes;
        if (parameters.Any(parameter => parameter.Shape == CliTypeShape.ManagedByReference))
            throw _rejections.Build(lowered, "takes a parameter by reference");
        // A frame resumes through a delegate over the method, or over its resumption stub when the method takes more
        // parameters than a delegate does (RuntimeAsyncResumers); the stub's frame takes no parameters.
        var resumes = RuntimeAsyncResumers.Needs(lowered.Signature) ? _resumers.Resolve(lowered) : lowered;
        return new(method, lowered, resumes, returnType, shape, result, parameters);
    }
}
