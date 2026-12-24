// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class InteropDeclarationReader : IInteropDeclarationReader
{
    private readonly IInteropAttributeReader _attributes;
    private readonly IJavaScriptImportBinder _imports;
    private readonly IGeneratedExportDecliner _exports;

    public InteropDeclarationReader(
        IInteropAttributeReader attributes,
        IJavaScriptImportBinder imports,
        IGeneratedExportDecliner exports)
    {
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));
    }

    public InteropDeclarations Read(MetadataReader reader, MethodDefinition method, EntityKey key, string methodName,
        MethodSignatureModel signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        var declarations = _attributes.Read(reader, method, key, signature.ParameterTypes.Length);
        declarations = _imports.Bind(declarations, method.RelativeVirtualAddress != 0, signature);
        declarations = _exports.Decline(reader, method, methodName, signature, declarations);
        var count = (declarations.Import ?? declarations.UnboundImport) is null ? 0 : 1;
        if (declarations.Export is not null) count++;
        if (declarations.WitImport is not null) count++;
        if (declarations.WitExport is not null) count++;
        if (declarations.WitPostReturn is not null) count++;
        return count <= 1
            ? declarations
            : throw InteropDeclarations.Invalid(key, "a method cannot declare more than one host/component interop boundary");
    }
}
