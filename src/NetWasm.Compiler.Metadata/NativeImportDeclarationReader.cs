// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata;

public sealed class NativeImportDeclarationReader(
    INativeParameterFactsReader parameters,
    INativeImportAttributeReader attributes) : INativeImportDeclarationReader
{
    private readonly INativeParameterFactsReader _parameters = parameters ??
        throw new ArgumentNullException(nameof(parameters));
    private readonly INativeImportAttributeReader _attributes = attributes ??
        throw new ArgumentNullException(nameof(attributes));

    public NativeImportDeclaration? Read(MetadataReader metadata, MethodDefinition method)
    {
        if ((method.Attributes & MethodAttributes.PinvokeImpl) == 0)
        {
            return null;
        }
        var import = method.GetImport();
        var signature = metadata.GetBlobReader(method.Signature);
        var header = signature.ReadSignatureHeader();
        if (header.IsGeneric)
        {
            signature.ReadCompressedInteger();
        }
        var parameterFacts = _parameters.Read(metadata, method, signature.ReadCompressedInteger());
        var attributeFacts = _attributes.Read(metadata, method, import);
        return new(
            import.Module.IsNil ? string.Empty :
                metadata.GetString(metadata.GetModuleReference(import.Module).Name),
            metadata.GetString(import.Name),
            import.Attributes,
            header.CallingConvention == SignatureCallingConvention.VarArgs,
            parameterFacts.HasMarshalling,
            attributeFacts.UnsupportedCallingConvention)
        {
            HasWasmImportLinkage = attributeFacts.HasWasmImportLinkage,
            TranslatesHResult = (method.ImplAttributes & MethodImplAttributes.PreserveSig) == 0,
            ParameterFlows = parameterFacts.Flows,
            MarshalAs = parameterFacts.MarshalAs,
        };
    }
}
