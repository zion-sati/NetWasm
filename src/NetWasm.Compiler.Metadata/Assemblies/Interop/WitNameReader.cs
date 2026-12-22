// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class WitNameReader : IWitNameReader
{
    public (string InterfaceName, string FunctionName) Read(MetadataReader reader, CustomAttribute attribute, EntityKey method,
        string declaration)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(declaration);
        var value = reader.GetBlobReader(attribute.Value);
        if (value.ReadUInt16() != 1)
            throw InteropDeclarations.Invalid(method, $"{declaration} has an invalid custom-attribute prolog");
        // One argument names a function of the world itself; two name an interface and its function.
        var worldFunction = ParameterCount(reader, attribute) == 1;
        var interfaceName = worldFunction ? string.Empty : value.ReadSerializedString();
        var functionName = value.ReadSerializedString();
        if (interfaceName is null || string.IsNullOrWhiteSpace(functionName) || value.ReadUInt16() != 0 || value.RemainingBytes != 0)
        {
            throw InteropDeclarations.Invalid(method,
                $"{declaration} must specify an interface and non-empty function name with no named arguments");
        }
        if (!worldFunction && interfaceName.Length == 0)
        {
            throw InteropDeclarations.Invalid(method,
                $"{declaration} names a world's own function with one argument: [{declaration}(\"{functionName}\")]");
        }
        return (interfaceName, functionName);
    }

    private static int ParameterCount(MetadataReader reader, CustomAttribute attribute)
    {
        var signature = attribute.Constructor.Kind == HandleKind.MethodDefinition
            ? reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).Signature
            : reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Signature;
        var blob = reader.GetBlobReader(signature);
        blob.ReadSignatureHeader();
        return blob.ReadCompressedInteger();
    }
}
