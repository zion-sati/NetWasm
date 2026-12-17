// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// Resolves UnsafeAccessorTypeAttribute names as the CLR does (TypeNameResolver.GetTypeHelper): the same parser, so
// the same syntax, whitespace and errors; an assembly-qualified name in that assembly, a name without one in the
// accessor's assembly and then in CoreLib; byrefs, pointers and arrays of what the rest names. A named assembly that
// forwards the type, as .NET's System.Runtime forwards to the core library, names the assembly it forwards to, as the
// CLR's type load follows forwarders. The program's assemblies are all there is to search; NetWasm does not load others
// at run time, so an assembly the program lacks fails as the CLR's load of a missing file does. The CLR binds an
// assembly's simple name ignoring case, and its core library is named System.Private.CoreLib.
// A name without an assembly that starts with '!' names the accessor's class type parameter "!N" or method type
// parameter "!!N" (TypeNameResolver.GetSimpleType). A constructed name resolves its definition and then each argument
// in order, each with its own assembly, and instantiates the definition as MakeGenericType does, with its checks in
// its order. A generic definition named without arguments is its instantiation over the accessor's class type
// parameters, as the CLR's accessor reads a definition's handle in a signature.
internal sealed class UnsafeAccessorTypeNameResolver : IUnsafeAccessorTypeNameResolver
{
    // CoreLib's parser sets no limit on a name's nodes (TypeNameParserHelpers.IsMaxDepthExceeded).
    private static readonly TypeNameParseOptions Unlimited = new() { MaxNodes = int.MaxValue };
    private const string DesktopCoreLibrary = "System.Private.CoreLib";

    private readonly FrozenDictionary<(string Assembly, string FullName), TypeDefinitionModel> _types;
    private readonly AssemblyIdentity _coreLibrary;
    // Each assembly's aliases and the program's type forwarders, read through the accessor's assembly.
    private readonly IReadOnlyDictionary<AssemblyIdentity, AssemblyIdentityAliases> _aliases;
    // The program's assembly names, its aliases' and its forwarding assemblies', in any case, to their own spelling.
    private readonly FrozenDictionary<string, string> _assemblies;
    private readonly IUnsafeAccessorGenericArgumentValidator _arguments;

    public UnsafeAccessorTypeNameResolver(IEnumerable<TypeDefinitionModel> types, AssemblyIdentity coreLibrary,
        IUnsafeAccessorGenericArgumentValidator arguments,
        IReadOnlyDictionary<AssemblyIdentity, AssemblyIdentityAliases>? aliases = null)
    {
        ArgumentNullException.ThrowIfNull(types);
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _types = types
            .GroupBy(type => (type.Key.Assembly.Name, type.FullName))
            .ToFrozenDictionary(group => group.Key, group => group.First());
        _coreLibrary = coreLibrary;
        _aliases = aliases ?? new Dictionary<AssemblyIdentity, AssemblyIdentityAliases>();
        var assemblies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [coreLibrary.Name] = coreLibrary.Name,
        };
        foreach (var (assembly, _) in _types.Keys) assemblies.TryAdd(assembly, assembly);
        foreach (var assembly in _aliases.Keys) assemblies.TryAdd(assembly.Name, assembly.Name);
        // The program's assemblies share one set of aliases and forwarders; each distinct set is read once.
        foreach (var assemblyAliases in _aliases.Values.Distinct())
        {
            foreach (var name in assemblyAliases.AssemblyNames) assemblies.TryAdd(name, name);
        }
        assemblies.TryAdd(DesktopCoreLibrary, coreLibrary.Name);
        _assemblies = assemblies.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    public UnsafeAccessorNamedType Resolve(string typeName, UnsafeAccessorTypeNameScope scope)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        ArgumentNullException.ThrowIfNull(scope);
        // An empty name fails to load rather than failing as an invalid argument, for compatibility.
        if (typeName.Length == 0) return UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.TypeLoad);
        if (!TypeName.TryParse(typeName, out var parsed, Unlimited))
            return UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.Argument);
        return Resolve(parsed, parsed.AssemblyName?.Name, scope);
    }

    private UnsafeAccessorNamedType Resolve(TypeName name, string? assembly, UnsafeAccessorTypeNameScope scope)
    {
        if (name.IsConstructedGenericType)
            return Instantiate(name, assembly, scope);
        if (name.IsByRef || name.IsPointer || name.IsArray)
        {
            var element = Resolve(name.GetElementType(), assembly, scope);
            if (element.Type is not { } type) return element;
            // The CLR makes no byref of a byref, and no pointer or array of one.
            if (type.Shape == CliTypeShape.ManagedByReference)
                return UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.TypeLoad);
            return new(name.IsByRef ? CliTypeIdentity.ManagedByReference(type)
                : name.IsPointer ? CliTypeIdentity.UnmanagedPointer(type)
                : name.IsSZArray ? CliTypeIdentity.SzArray(type)
                : CliTypeIdentity.Array(type, name.GetArrayRank()));
        }
        if (assembly is null && Outermost(name).FullName is ['!', ..] variable)
            return Variable(variable, scope);

        var lookup = Definition(name, assembly, scope.Assembly);
        if (lookup.Definition is not { } definition) return UnsafeAccessorNamedType.Fails(lookup.Failure);
        if (definition.GenericArity == 0) return new(CliTypeIdentity.FromDefinition(definition));
        return new(CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition),
            [.. Enumerable.Range(0, definition.GenericArity).Select(index => CliTypeIdentity.GenericParameter(false, index))]));
    }

    // RuntimeType.MakeGenericType's checks, after the definition and every argument resolve: a definition that is
    // not generic, then the argument count, then an argument no instantiation takes, then the constraints.
    private UnsafeAccessorNamedType Instantiate(TypeName name, string? assembly, UnsafeAccessorTypeNameScope scope)
    {
        var definitionName = name.GetGenericTypeDefinition();
        TypeDefinitionModel? definition = null;
        if (assembly is null && Outermost(definitionName).FullName is ['!', ..] variable)
        {
            var named = Variable(variable, scope);
            if (named.Failure is not null) return named;
        }
        else
        {
            var lookup = Definition(definitionName, assembly, scope.Assembly);
            if (lookup.Definition is null) return UnsafeAccessorNamedType.Fails(lookup.Failure);
            definition = lookup.Definition;
        }

        var names = name.GetGenericArguments();
        var arguments = new CliTypeIdentity[names.Length];
        for (var index = 0; index < names.Length; index++)
        {
            var argument = Resolve(names[index], names[index].AssemblyName?.Name, scope);
            if (argument.Type is not { } type) return argument;
            arguments[index] = type;
        }

        if (definition is not { GenericArity: > 0 })
            return UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.InvalidOperation);
        ImmutableArray<CliTypeIdentity> instantiation = [.. arguments];
        if (arguments.Length != definition.GenericArity ||
            arguments.Any(argument => argument.Shape is CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer
                or CliTypeShape.FunctionPointer || argument.StackKind == CliValueKind.Void) ||
            !_arguments.Admits(definition, instantiation, scope))
            return UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.Argument);
        return new(CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition), instantiation));
    }

    // "!N" or "!!N": a zero-based index, digits only, into the accessor's class or method type parameters.
    private static UnsafeAccessorNamedType Variable(string name, UnsafeAccessorTypeNameScope scope)
    {
        var method = name.StartsWith("!!", StringComparison.Ordinal);
        if (!uint.TryParse(name.AsSpan(method ? 2 : 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
            index >= (uint)(method ? scope.MethodArity : scope.TypeArity))
            return UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.TypeLoad);
        return new(CliTypeIdentity.GenericParameter(method, (int)index));
    }

    private static TypeName Outermost(TypeName name)
    {
        while (name.IsNested) name = name.DeclaringType;
        return name;
    }

    private (TypeDefinitionModel? Definition, UnsafeAccessorFailure Failure) Definition(TypeName name, string? assembly,
        AssemblyIdentity accessorAssembly)
    {
        TypeDefinitionModel? definition;
        if (assembly is null)
        {
            definition = _types.GetValueOrDefault((accessorAssembly.Name, name.FullName)) ??
                _types.GetValueOrDefault((_coreLibrary.Name, name.FullName));
        }
        else if (_assemblies.TryGetValue(assembly, out var known))
        {
            definition = _types.GetValueOrDefault((_aliases.GetValueOrDefault(accessorAssembly)
                .Canonicalize(new AssemblyIdentity(known), name.FullName).Name, name.FullName));
        }
        else
        {
            return (null, UnsafeAccessorFailure.FileNotFound);
        }
        return (definition, UnsafeAccessorFailure.TypeLoad);
    }
}
