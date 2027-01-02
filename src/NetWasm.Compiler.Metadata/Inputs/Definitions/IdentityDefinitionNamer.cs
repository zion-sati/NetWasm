// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Hashing;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>
/// Names one image's definitions by what the source calls them, so an edit elsewhere in the assembly leaves the names as they
/// were: a member by its type, name and signature, what the compiler makes of a method by that method instead of the method's
/// place in its type, an anonymous type by its properties instead of its place in the assembly, and a cached method group by
/// the method and the delegate instead of its place in the cache. The closure of a lambda or a local function is also
/// named by what it holds: the C# compiler calls it the same whatever that is, and to a running program one that holds something
/// else is another type. Two definitions have one name only where the source has two alike.
/// </summary>
internal sealed partial class IdentityDefinitionNamer : IDefinitionNamer
{
    private const string AnonymousType = "<>f__AnonymousType";
    private const string Closure = "<>c__DisplayClass";

    private readonly MetadataReader _reader;
    private readonly IOrdinalOwnerFinder _owners;
    private readonly IGeneratedNameOrdinalRewriter _names;
    private readonly ISignatureContentWriter _signatures;
    private readonly IEntityFingerprinter _entities;
    private readonly Dictionary<TypeDefinitionHandle, string> _types = [];

    public IdentityDefinitionNamer(MetadataReader reader, IOrdinalOwnerFinder owners, IGeneratedNameOrdinalRewriter names,
        ISignatureContentWriter signatures, IEntityFingerprinterFactory entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _owners = owners ?? throw new ArgumentNullException(nameof(owners));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _entities = entities.Create(reader, this, DefinitionNames.Image);
    }

    public UInt128 Name(EntityHandle definition) => Fingerprint(MemoryMarshal.AsBytes((definition.Kind switch
    {
        HandleKind.TypeDefinition => Type((TypeDefinitionHandle)definition),
        HandleKind.MethodDefinition => Method((MethodDefinitionHandle)definition),
        HandleKind.FieldDefinition => Field((FieldDefinitionHandle)definition),
        HandleKind.PropertyDefinition => Property((PropertyDefinitionHandle)definition),
        HandleKind.EventDefinition => Event((EventDefinitionHandle)definition),
        _ => throw new ArgumentException($"A {definition.Kind} is no definition.", nameof(definition)),
    }).AsSpan()));

    private string Type(TypeDefinitionHandle type)
    {
        if (_types.TryGetValue(type, out var known)) return known;
        var definition = _reader.GetTypeDefinition(type);
        var name = _reader.GetString(definition.Name);
        var own = name.StartsWith(AnonymousType, StringComparison.Ordinal)
            ? $"{AnonymousType}({string.Join(',', definition.GetProperties().Select(property => _reader.GetString(_reader.GetPropertyDefinition(property).Name)))})"
            : _names.Rewrite(name, ordinal => MethodBehind(type, ordinal));
        var declaring = definition.GetDeclaringType();
        // Without what it holds while that is read, for a field may name the type.
        _types[type] = declaring.IsNil ? $"{_reader.GetString(definition.Namespace)}.{own}" : $"{Type(declaring)}/{own}";
        return name.StartsWith(Closure, StringComparison.Ordinal) ? _types[type] += Held(definition) : _types[type];
    }

    private string Held(TypeDefinition type) => $"<{_entities.Fingerprint(type.BaseType):x32}:{string.Join(';', type.GetFields()
        .Select(_reader.GetFieldDefinition)
        .Where(static field => (field.Attributes & FieldAttributes.Static) == 0)
        .Select(field => $"{_reader.GetString(field.Name)}:{Signature(field.Signature)}"))}>";

    private string Method(MethodDefinitionHandle method)
    {
        var type = _reader.GetMethodDefinition(method).GetDeclaringType();
        return $"{Type(type)}::{Own(method, type)}";
    }

    private string Own(MethodDefinitionHandle method, TypeDefinitionHandle type)
    {
        var definition = _reader.GetMethodDefinition(method);
        return $"{_names.Rewrite(_reader.GetString(definition.Name), ordinal => MethodBehind(type, ordinal))}({Signature(definition.Signature)})";
    }

    private string Field(FieldDefinitionHandle field)
    {
        var definition = _reader.GetFieldDefinition(field);
        var type = definition.GetDeclaringType();
        var name = _names.Rewrite(_reader.GetString(definition.Name), ordinal => MethodBehind(type, ordinal));
        return $"{Type(type)}::{CachedMethodGroup().Replace(name, "<>__")}:{Signature(definition.Signature)}";
    }

    private string Property(PropertyDefinitionHandle property)
    {
        var definition = _reader.GetPropertyDefinition(property);
        return $"{Type(definition.GetDeclaringType())}::{_reader.GetString(definition.Name)}[{Signature(definition.Signature)}]";
    }

    private string Event(EventDefinitionHandle @event)
    {
        var definition = _reader.GetEventDefinition(@event);
        return $"{Type(definition.GetDeclaringType())}::{_reader.GetString(definition.Name)}!";
    }

    private string MethodBehind(TypeDefinitionHandle type, int ordinal) =>
        _owners.Find(type, ordinal) is { IsNil: false } method
            ? $"{{{Own(method, _reader.GetMethodDefinition(method).GetDeclaringType())}}}"
            : string.Create(CultureInfo.InvariantCulture, $"?{ordinal}");

    private string Signature(BlobHandle signature)
    {
        var content = new ArrayBufferWriter<byte>();
        _signatures.Write(content, SignatureForm.Member, _reader.GetBlobReader(signature), _entities);
        return Fingerprint(content.WrittenSpan).ToString("x32", CultureInfo.InvariantCulture);
    }

    private static UInt128 Fingerprint(ReadOnlySpan<byte> content) => XxHash128.HashToUInt128(content);

    [GeneratedRegex(@"^<\d+>__", RegexOptions.CultureInvariant)]
    private static partial Regex CachedMethodGroup();
}
