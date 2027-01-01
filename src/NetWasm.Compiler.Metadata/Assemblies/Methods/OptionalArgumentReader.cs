// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

internal sealed class OptionalArgumentReader : IOptionalArgumentReader
{
    public bool Read(MetadataCompilationSnapshot metadata, MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(method);
        var declared = method.Signature.ParameterTypes.Length;
        if (declared == 0) return true;
        var source = metadata.Assemblies.First(assembly => assembly.Identity == method.Key.Assembly).Metadata;
        var handle = (MethodDefinitionHandle)source.Tokens.Handle(method.Key.MetadataToken);
        // A parameter without a row of its own is not optional, and the row numbered 0 describes the return value.
        return source.Reader.GetMethodDefinition(handle).GetParameters().Select(source.Reader.GetParameter)
            .Count(static parameter => parameter.SequenceNumber != 0 && (parameter.Attributes & ParameterAttributes.Optional) != 0) == declared;
    }
}
