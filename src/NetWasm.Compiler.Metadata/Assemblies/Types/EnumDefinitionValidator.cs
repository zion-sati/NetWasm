// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

// An enum keeps its value in its one field named value__. A type based on a type named System.Enum that declares no such
// field, or several, is not a valid enum, or its base is a namesake of CoreLib's System.Enum, such as the program's own;
// either way it fails here, before a signature naming it is decoded.
internal sealed class EnumDefinitionValidator : IEnumDefinitionValidator
{
    private readonly IEnumBaseChecker _enums;
    private readonly ITypeDefinitionNameReader _names;

    public EnumDefinitionValidator(IEnumBaseChecker enums, ITypeDefinitionNameReader names)
    {
        _enums = enums ?? throw new ArgumentNullException(nameof(enums));
        _names = names ?? throw new ArgumentNullException(nameof(names));
    }

    public void Validate(MetadataReader reader, string path)
    {
        ArgumentNullException.ThrowIfNull(reader);
        foreach (var handle in reader.TypeDefinitions)
        {
            var definition = reader.GetTypeDefinition(handle);
            if (!_enums.Check(reader, definition.BaseType)) continue;
            var valueFields = 0;
            foreach (var field in definition.GetFields())
            {
                if (reader.StringComparer.Equals(reader.GetFieldDefinition(field).Name, "value__")) valueFields++;
            }
            if (valueFields == 1) continue;
            var (typeNamespace, typeName) = _names.Read(reader, DefinitionNames.Image, handle);
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                $"type '{(typeNamespace.Length == 0 ? typeName : typeNamespace + "." + typeName)}' in '{path}' derives " +
                $"from a type named System.Enum but declares {valueFields} 'value__' fields, not one: it is not a valid " +
                "enum, or its base is a namesake of CoreLib's System.Enum, which is not supported"));
        }
    }
}
