// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

// A few types with their bases and members, as a lookup sees them.
internal sealed class LookupWorld : ITypeDefinitionResolver, IBaseTypeResolver, IMethodRepository, IFieldRepository,
    IMethodInstanceResolver, ISymbolFormatter, IMetadataPropertyAccessorResolver
{
    public static readonly AssemblyIdentity Assembly = new("Lookups");
    public static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    public static readonly CliTypeIdentity Long = CliTypeIdentity.FromStackKind(CliValueKind.I8);
    public static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly Dictionary<EntityKey, TypeDefinitionModel> _types = [];
    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];
    private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];
    private readonly Dictionary<CliTypeIdentity, EntityKey> _keys = [];
    private readonly Dictionary<CliTypeIdentity, CliTypeIdentity> _bases = [];
    private readonly Dictionary<EntityKey, PropertyDefinitionModel> _properties = [];
    private int _token;

    public CliTypeIdentity Type(string name, CliTypeIdentity? baseType = null, int arity = 0, bool isInterface = false)
    {
        var type = CliTypeIdentity.Named(Assembly, "Test", name, isValueType: false);
        var key = new EntityKey(Assembly, 0x02000000 + ++_token);
        _types.Add(key, new(key, "Test", name, false, [], []) { GenericArity = arity, IsInterface = isInterface });
        _keys.Add(type, key);
        if (baseType is not null) Derive(type, baseType);
        return type;
    }

    public void Derive(CliTypeIdentity type, CliTypeIdentity baseType) => _bases.Add(type, baseType);

    // A public instance method unless told otherwise.
    public MethodDefinitionModel Method(CliTypeIdentity owner, string name, CliTypeIdentity[] parameters, bool isStatic = false,
        bool isPublic = true, bool isPrivate = false, int arity = 0)
    {
        var type = _types[_keys[owner]];
        var method = new MethodDefinitionModel(new(Assembly, 0x06000000 + ++_token), type.Key, name, isStatic, new(Int, [.. parameters]), 1)
        {
            IsPublic = isPublic,
            IsPrivate = isPrivate,
            GenericArity = arity,
        };
        _methods.Add(method.Key, method);
        _types[type.Key] = type with { Methods = type.Methods.Add(method.Key) };
        return method;
    }

    public FieldDefinitionModel Field(CliTypeIdentity owner, string name, CliTypeIdentity fieldType, bool isStatic = false,
        bool isPublic = true, bool isPrivate = false)
    {
        var type = _types[_keys[owner]];
        var field = new FieldDefinitionModel(new(Assembly, 0x04000000 + ++_token), type.Key, name, fieldType.StackKind, isStatic)
        {
            SignatureType = fieldType,
            IsPublic = isPublic,
            IsPrivate = isPrivate,
        };
        _fields.Add(field.Key, field);
        _types[type.Key] = type with { Fields = type.Fields.Add(field.Key) };
        return field;
    }

    // The property the accessors, already declared, belong to.
    public void Property(string name, CliTypeIdentity propertyType, CliTypeIdentity[] index, MethodDefinitionModel? getter, MethodDefinitionModel? setter)
    {
        var owner = (getter ?? setter)!.DeclaringType;
        var property = new PropertyDefinitionModel(new(Assembly, 0x17000000 + ++_token), owner, name, propertyType, [.. index], getter?.Key, setter?.Key);
        if (getter is not null) _properties.Add(getter.Key, property);
        if (setter is not null) _properties.Add(setter.Key, property);
    }

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => _types[_keys[Definition(identity)]];

    public CliTypeIdentity? Resolve(CliTypeIdentity type) => _bases.GetValueOrDefault(type);

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

    public FieldDefinitionModel GetField(EntityKey key) => _fields[key];

    public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
        int ilOffset, CliGenericContext? genericContext = null)
    {
        var method = _methods[new(source, metadataToken)];
        Assert.Equal(Format(method), methodDisplayName);
        var owner = _keys.Single(type => type.Value == method.DeclaringType).Key;
        var arguments = genericContext!.Value.TypeArguments;
        return new(method, arguments.IsEmpty ? owner : CliTypeIdentity.GenericInstantiation(owner, arguments), [],
            new(method.Signature.ReturnSignatureType.Substitute(arguments),
                [.. method.Signature.ParameterSignatureTypes.Select(parameter => parameter.Substitute(arguments))]));
    }

    public string Format(EntityKey key) => $"{_types[key].Namespace}.{_types[key].Name}";

    public string Format(MethodDefinitionModel method) => $"{method.Name}()";

    public PropertyInstanceModel? Resolve(MethodInstanceModel accessor) =>
        _properties.TryGetValue(accessor.Definition.Key, out var property)
            ? new(property, accessor.DeclaringType, property.PropertyType, property.IndexParameterTypes,
                Accessor(property.Getter), Accessor(property.Setter))
            : null;

    private MethodInstanceModel? Accessor(EntityKey? key) =>
        key is { } method ? ResolveMethodInstance(method.Assembly, method.MetadataToken, Format(_methods[method]), 0, new CliGenericContext([], [])) : null;

    private static CliTypeIdentity Definition(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType! : type;
}

// The type, then its bases, every shape alike.
internal sealed class WorldChains(LookupWorld world) : ILookupTypeChainReader
{
    public IEnumerable<CliTypeIdentity> Read(CliTypeIdentity runtimeType)
    {
        for (CliTypeIdentity? type = runtimeType; type is not null; type = world.Resolve(type)) yield return type;
    }
}

// Accepts exactly the pairs it is given.
internal sealed class AcceptedPairs(params (CliTypeIdentity Parameter, CliTypeIdentity Argument)[] pairs) : ILookupArgumentMatcher
{
    public bool Matches(CliTypeIdentity parameter, CliTypeIdentity argument) => pairs.Contains((parameter, argument));
}

internal static class Lookups
{
    public const int Everything = LookupFlags.Default | LookupFlags.NonPublic;

    public static MemberLookup Of(MemberLookupKind kind, string name, int flags, params CliTypeIdentity[] parameters) =>
        new(kind, name, flags, [.. parameters], null);
}
