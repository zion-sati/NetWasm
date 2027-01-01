// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Inputs;

internal sealed class AssemblyShapeFingerprinter : IAssemblyShapeFingerprinter
{
    private readonly ISignatureContentWriter _signatures;
    private readonly IModuleShapeFingerprinter _modules;
    private readonly IExtensionMarkFinder _extensions;
    private readonly IDefinitionEnumerator _definitions;
    private readonly IDefinitionNameReader _names;
    private readonly IDefinitionShapeFingerprinter _shapes;

    public AssemblyShapeFingerprinter(ISignatureContentWriter signatures, IModuleShapeFingerprinter modules, IExtensionMarkFinder extensions,
        IDefinitionEnumerator definitions, IDefinitionNameReader names, IDefinitionShapeFingerprinter shapes)
    {
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _modules = modules ?? throw new ArgumentNullException(nameof(modules));
        _extensions = extensions ?? throw new ArgumentNullException(nameof(extensions));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
    }

    public AssemblyShape Fingerprint(ManagedAssembly assembly, IEntityFingerprinter entities)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(entities);
        var reader = assembly.Reader;
        var part = new ShapeHash(reader, _signatures, entities);
        var whole = new ShapeHash(reader, _signatures, entities);
        var module = _modules.Fingerprint(assembly, part);
        whole.Fingerprint(module);
        var hasExtensions = !_extensions.Find(reader, reader.GetAssemblyDefinition().GetCustomAttributes()).IsNil;
        whole.Int(hasExtensions ? 1 : 0);
        foreach (var handle in reader.AssemblyReferences)
        {
            whole.Token(handle);
            whole.Int((int)reader.GetAssemblyReference(handle).Flags);
        }
        for (var row = 1; row <= reader.GetTableRowCount(TableIndex.ModuleRef); row++) whole.Token(MetadataTokens.ModuleReferenceHandle(row));
        foreach (var definition in _definitions.Enumerate(reader))
        {
            whole.Token(definition);
            whole.String(_names.Read(reader, definition).Name);
            var shape = _shapes.Fingerprint(reader, definition, part);
            whole.Fingerprint(shape.Shape);
            whole.Fingerprint(shape.Annotations);
            // Initial data (array and span literals) is read by bodies, so it is shape.
            if (definition.Kind == HandleKind.FieldDefinition)
                whole.Bytes(assembly.Fields[assembly.Tokens.Of(definition)].InitialData.AsSpan());
        }
        return new(whole.Finish().Shape, module, hasExtensions);
    }
}
