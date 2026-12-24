// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class JSExportReader : IJSExportReader
{
    public InteropExportDeclaration Read(MetadataReader reader, CustomAttribute attribute, EntityKey method)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var value = reader.GetBlobReader(attribute.Value);
        if (value.ReadUInt16() != 1) throw InteropDeclarations.Invalid(method, "JSExport has an invalid custom-attribute prolog");
        var exportName = value.RemainingBytes == sizeof(ushort) ? null : value.ReadSerializedString();
        if (value.ReadUInt16() != 0 || value.RemainingBytes != 0 || exportName is not null && string.IsNullOrWhiteSpace(exportName))
        {
            throw InteropDeclarations.Invalid(method,
                "JSExport may specify one non-empty export name and no named arguments");
        }
        return new InteropExportDeclaration(exportName);
    }
}
