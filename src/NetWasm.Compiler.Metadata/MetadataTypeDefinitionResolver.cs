// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataTypeDefinitionResolver : ITypeDefinitionResolver
{
    private readonly FrozenDictionary<(string Assembly, string FullName),
        TypeDefinitionModel> _types;
    private readonly FrozenSet<string> _assemblies;
    private readonly ImmutableDictionary<string, string> _aliases;
    private readonly ITypeFinder _typeFinder;
    private readonly IMetadataAvailabilityValidator _availability;
    // The definitions found, by the identity that named them. The compiler resolves the same identities over and over
    // (each type relationship it classifies, each runtime type it adds): on the #253 SampleApp about 2.6 s of the
    // closures' main thread went to hashing an identity's assembly and full name into the tables below, where the
    // identity carries its hash. A failure is not kept: it throws each time.
    private readonly ConcurrentDictionary<CliTypeIdentity, TypeDefinitionModel> _resolved = new();

    public MetadataTypeDefinitionResolver(
        ImmutableArray<TypeDefinitionModel> types,
        ImmutableDictionary<string, string> aliases,
        ITypeFinder typeFinder,
        IMetadataAvailabilityValidator availability)
        : this(Index(types), aliases, typeFinder, availability)
    {
    }

    public MetadataTypeDefinitionResolver(
        FrozenDictionary<(string Assembly, string FullName), TypeDefinitionModel> types,
        ImmutableDictionary<string, string> aliases,
        ITypeFinder typeFinder,
        IMetadataAvailabilityValidator availability)
    {
        _types = types;
        _assemblies = types.Keys.Select(static key => key.Assembly).ToFrozenSet(StringComparer.Ordinal);
        _aliases = aliases;
        _typeFinder = typeFinder;
        _availability = availability;
    }

    // Types by assembly and full name; a duplicate is refused.
    internal static FrozenDictionary<(string Assembly, string FullName), TypeDefinitionModel> Index(
        IEnumerable<TypeDefinitionModel> types)
    {
        var index = new Dictionary<(string Assembly, string FullName), TypeDefinitionModel>();
        foreach (var type in types) index.Add((type.Key.Assembly.Name, type.FullName), type);
        return index.ToFrozenDictionary();
    }

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
    {
        _availability.Validate();
        ArgumentNullException.ThrowIfNull(identity);
        if (_resolved.TryGetValue(identity, out var resolved)) return resolved;
        resolved = Resolve(identity);
        _resolved.TryAdd(identity, resolved);
        return resolved;
    }

    private TypeDefinitionModel Resolve(CliTypeIdentity identity)
    {
        if (identity.Shape == CliTypeShape.Primitive)
        {
            return _typeFinder.FindType(PrimitiveTypeName(identity), $"the primitive type {identity}");
        }

        var definitionIdentity = identity.Shape == CliTypeShape.GenericInstantiation
            ? identity.ElementType!
            : identity;
        if (definitionIdentity.Shape != CliTypeShape.Named ||
            definitionIdentity.Assembly is not AssemblyIdentity assembly ||
            definitionIdentity.FullName is not string fullName)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                $"type identity '{identity}' does not name a type definition"));
        }

        var assemblyName = _aliases.TryGetValue(assembly.Name, out var alias)
            ? alias
            : assembly.Name;
        if (_types.TryGetValue((assemblyName, fullName), out var definition)) return definition;
        var message = $"type identity '{identity}' was not found";
        // A type an assembly the compilation has lacks is an API NetWasm lacks: a method whose IL names it compiles to
        // a body that throws TypeLoadException, and the reader that decodes the method says where. An assembly the
        // compilation lacks altogether is a missing reference, which stays an error.
        throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.AssemblyResolution, message)
        {
            MissingMember = _assemblies.Contains(assemblyName)
                ? new(MissingMemberKind.Type, fullName, "", 0, message) { Assembly = assembly.Name }
                : null,
        });
    }

    private static string PrimitiveTypeName(CliTypeIdentity identity) =>
        PrimitiveTypeNames.TryGetFullName(identity.CanonicalName, out var name)
            ? name
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                $"primitive type identity '{identity}' has no type definition"));
}
