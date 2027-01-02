// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.PlatformServices;

// The types a platform's resolution reads: each with its base type and the methods it declares.
internal sealed class PlatformTypes : ITypeFinder, ITypeDefinitionResolver, ITypeIdentityResolver, IMethodRepository,
    IMethodInstanceResolver, ISymbolFormatter, IBaseTypeResolver
{
    public const string AttributeName = "System.Runtime.InteropServices.WebAssembly.NetWasmPlatformAttribute";

    public static readonly AssemblyIdentity CoreLib = new("CoreLib");
    public static readonly AssemblyIdentity Application = new("Application");

    private readonly Dictionary<CliTypeIdentity, (TypeDefinitionModel Definition, CliTypeIdentity? Base)> _types = [];
    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];

    public PlatformTypes()
    {
        Define("System", "Object", CoreLib);
        Define("System", "Type", CoreLib);
        Attribute = Define("System.Runtime.InteropServices.WebAssembly", "NetWasmPlatformAttribute", CoreLib);
        Platform = Define("System.Runtime.InteropServices.WebAssembly", "NetWasmPlatform", CoreLib, methods: ["get_Timers"]);
    }

    public CliTypeIdentity Attribute { get; }

    public CliTypeIdentity Platform { get; }

    // A method is named "!name" where it is private, and "name(1)" where it takes a parameter.
    public CliTypeIdentity Define(string @namespace, string name, AssemblyIdentity? assembly = null,
        CliTypeIdentity? baseType = null, Func<TypeDefinitionModel, TypeDefinitionModel>? shape = null, params string[] methods)
    {
        var key = new EntityKey(assembly ?? Application, 0x02000001 + _types.Count);
        var keys = methods.Select(method => Method(key, method)).ToImmutableArray();
        var definition = new TypeDefinitionModel(key, @namespace, name, false, [], keys);
        var identity = CliTypeIdentity.Named(key.Assembly, @namespace, name, isValueType: false);
        _types.Add(identity, (shape is null ? definition : shape(definition), baseType));
        return identity;
    }

    public TypeDefinitionModel FindType(string fullName, string feature) =>
        _types.Values.Single(type => type.Definition.FullName == fullName).Definition;

    public CliTypeIdentity FindIdentity(string fullName) => GetTypeIdentity(FindType(fullName, "a test").Key);

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) => _types[type].Definition;

    public CliTypeIdentity GetTypeIdentity(EntityKey type) => _types.Single(pair => pair.Value.Definition.Key == type).Key;

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

    public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
        int ilOffset, CliGenericContext? genericContext = null)
    {
        var method = _methods[new EntityKey(source, metadataToken)];
        return new(method, GetTypeIdentity(method.DeclaringType), [], method.Signature);
    }

    public string Format(EntityKey key) => key.ToString();

    public string Format(MethodDefinitionModel method) => method.Name;

    public CliTypeIdentity? Resolve(CliTypeIdentity type) => _types[type].Base;

    private EntityKey Method(EntityKey owner, string name)
    {
        var parameters = name.EndsWith("(1)", StringComparison.Ordinal) ? new[] { CliValueKind.I4 } : [];
        var method = new MethodDefinitionModel(new EntityKey(owner.Assembly, 0x06000001 + _methods.Count), owner,
            name.TrimStart('!').Replace("(1)", "", StringComparison.Ordinal), false,
            MethodSignatureModel.Create(CliValueKind.Void, parameters), 1)
        {
            IsPublic = name[0] != '!',
        };
        _methods.Add(method.Key, method);
        return method.Key;
    }
}
