// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.Fields;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Assemblies;

internal sealed class AssemblyDefinitionReader : IAssemblyDefinitionReader
{
    private readonly IFieldDefinitionReader _fields;
    private readonly IMethodDefinitionReader _methods;
    private readonly IPropertyDefinitionReader _properties;
    private readonly ITypeDefinitionReader _types;
    private readonly IFieldInitialDataReader _initialData;
    private readonly IValueTypeBaseChecker _valueTypes;
    private readonly IFeatureSwitchNameReader _featureSwitches;
    private readonly IAttributeFinder _attributes;

    public AssemblyDefinitionReader(
        IFieldDefinitionReader fields,
        IMethodDefinitionReader methods,
        IPropertyDefinitionReader properties,
        ITypeDefinitionReader types,
        IFieldInitialDataReader initialData,
        IValueTypeBaseChecker valueTypes,
        IFeatureSwitchNameReader featureSwitches,
        IAttributeFinder attributes)
    {
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _properties = properties ?? throw new ArgumentNullException(nameof(properties));
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _initialData = initialData ?? throw new ArgumentNullException(nameof(initialData));
        _valueTypes = valueTypes ?? throw new ArgumentNullException(nameof(valueTypes));
        _featureSwitches = featureSwitches ?? throw new ArgumentNullException(nameof(featureSwitches));
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
    }

    public AssemblyDefinitions Read(PEReader image, AssemblyDefinitionTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var reader = tables.Reader;
        var definitions = new AssemblyDefinitions(reader, tables.Identity, tables.Tokens, tables.Names, tables.Signatures);
        foreach (var handle in reader.TypeDefinitions)
        {
            var definition = reader.GetTypeDefinition(handle);
            var key = new EntityKey(tables.Identity, tables.Tokens.Of(handle));
            var fields = ReadFields(definition, key);
            var methods = ReadMethods(definition, new(key,
                _attributes.Find(reader, definition.GetCustomAttributes(), "System.Diagnostics.StackTraceHiddenAttribute") is not null,
                _valueTypes.Check(reader, definition.BaseType), definition.GetGenericParameters().Count != 0));
            ReadProperties(definition, key);
            definitions.Types.Add(key.MetadataToken, _types.Read(tables, handle, fields, methods));
        }
        _initialData.Read(image, definitions);
        return definitions;

        ImmutableArray<FieldDefinitionModel> ReadFields(TypeDefinition definition, EntityKey type)
        {
            var handles = definition.GetFields();
            var fields = ImmutableArray.CreateBuilder<FieldDefinitionModel>(handles.Count);
            foreach (var handle in handles)
            {
                var field = _fields.Read(tables, type, handle);
                definitions.Fields.Add(field.Key.MetadataToken, field);
                fields.Add(field);
            }
            return fields.MoveToImmutable();
        }

        // The type's own methods; those compiled beside them are only kept.
        ImmutableArray<EntityKey> ReadMethods(TypeDefinition definition, DeclaringTypeFacts type)
        {
            var handles = definition.GetMethods();
            var keys = ImmutableArray.CreateBuilder<EntityKey>(handles.Count);
            foreach (var handle in handles)
            {
                keys.Add(new EntityKey(tables.Identity, tables.Tokens.Of(handle)));
                foreach (var method in _methods.Read(tables, type, handle)) definitions.Methods.Add(method.Key.MetadataToken, method);
            }
            return keys.MoveToImmutable();
        }

        void ReadProperties(TypeDefinition definition, EntityKey type)
        {
            foreach (var handle in definition.GetProperties())
            {
                var property = _properties.Read(tables, type, handle);
                if (property.Getter is { } getter &&
                    _featureSwitches.Read(reader, reader.GetPropertyDefinition(handle)) is { } featureSwitch)
                {
                    definitions.Methods[getter.MetadataToken] =
                        definitions.Methods[getter.MetadataToken] with { FeatureSwitch = featureSwitch };
                }
                definitions.Properties.Add(property.Key.MetadataToken, property);
            }
        }
    }
}
