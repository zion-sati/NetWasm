// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// .NET's JSExport generator leaves the method as written and adds a wrapper beside it, which .NET's browser runtime
// registers. NetWasm exports the method itself; one whose shape its interop does not take JavaScript cannot call, where
// NetWasm's own export is an error.
internal sealed class GeneratedExportDecliner : IGeneratedExportDecliner
{
    private readonly IGeneratedExportWrapperFinder _wrappers;
    private readonly IJavaScriptExportSignatureValidator _signatures;

    public GeneratedExportDecliner(IGeneratedExportWrapperFinder wrappers, IJavaScriptExportSignatureValidator signatures)
    {
        _wrappers = wrappers ?? throw new ArgumentNullException(nameof(wrappers));
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    }

    public InteropDeclarations Decline(MetadataReader reader, MethodDefinition method, string methodName,
        MethodSignatureModel signature, InteropDeclarations declarations)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(declarations);
        return declarations.Export is { } export && _wrappers.Find(reader, method, methodName) &&
            _signatures.Validate(signature, export.MarshalAs) is { } reason
                ? declarations with { Export = null, Declined = new("JSExport", reason) }
                : declarations;
    }
}
