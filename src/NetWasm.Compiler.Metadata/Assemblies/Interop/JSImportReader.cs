// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class JSImportReader : IJSImportReader
{
    public InteropImportDeclaration Read(MetadataReader reader, CustomAttribute attribute, EntityKey method)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var value = reader.GetBlobReader(attribute.Value);
        if (value.ReadUInt16() != 1) throw InteropDeclarations.Invalid(method, "JSImport has an invalid custom-attribute prolog");
        var functionName = value.ReadSerializedString();
        var moduleName = value.RemainingBytes == sizeof(ushort) ? null : value.ReadSerializedString();
        if (string.IsNullOrWhiteSpace(functionName) || value.ReadUInt16() != 0 || value.RemainingBytes != 0)
        {
            throw InteropDeclarations.Invalid(method,
                "JSImport must specify one non-empty function name, an optional module name, and no named arguments");
        }
        return new InteropImportDeclaration(functionName, moduleName);
    }
}
