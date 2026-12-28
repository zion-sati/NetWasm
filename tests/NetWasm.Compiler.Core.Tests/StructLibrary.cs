// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests;

// Structs a test defines by their fields and the methods they declare.
internal sealed class StructLibrary : ITypeDefinitionResolver, IFieldRepository, IMethodRepository
{
    public static readonly AssemblyIdentity Assembly = new("library");
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly Dictionary<string, TypeDefinitionModel> _types = [];
    private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];
    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];
    private readonly CliTypeIdentity _nullable;
    private int _tokens;

    public StructLibrary()
    {
        _nullable = Define("Nullable`1", [("hasValue", CliTypeIdentity.Primitive("bool", CliValueKind.I4)),
            ("value", CliTypeIdentity.GenericParameter(method: false, 0))], "Equals", "GetHashCode");
        Planner = new(this, this, this, new NullableTypeResolver());
    }

    public StructComparisonPlanner Planner { get; }

    // How often each type was looked up.
    public Dictionary<string, int> Asked { get; } = [];

    public CliTypeIdentity Nullable(CliTypeIdentity type) => CliTypeIdentity.GenericInstantiation(_nullable, [type]);

    public CliTypeIdentity Define(string name, (string Name, CliTypeIdentity Type)[] fields, params string[] methods) =>
        Define(name, fields, 0, methods);

    public CliTypeIdentity Define(string name, (string Name, CliTypeIdentity Type)[] fields, int length, params string[] methods)
    {
        var key = new EntityKey(Assembly, ++_tokens);
        var fieldKeys = fields.Select(field =>
        {
            var fieldKey = new EntityKey(Assembly, ++_tokens);
            _fields.Add(fieldKey, new(fieldKey, key, field.Name, field.Type, isStatic: false));
            return fieldKey;
        }).ToImmutableArray();
        var methodKeys = methods.Select(method =>
        {
            var methodKey = new EntityKey(Assembly, ++_tokens);
            _methods.Add(methodKey, Declared(methodKey, key, method));
            return methodKey;
        }).ToImmutableArray();
        _types.Add("System." + name, new(key, "System", name, IsValueType: true, fieldKeys, methodKeys) { InlineArrayLength = length });
        return CliTypeIdentity.Named(Assembly, "System", name, isValueType: true);
    }

    public string[] Names(CliTypeIdentity type, StructComparison comparison) =>
        [.. Planner.Plan(type, comparison).Select(static field => string.Join('.', field.Path.Select(static step =>
            step.Field.Definition.Name + (step.Element == 0 ? "" : $"[{step.Element}]"))) +
            (field.Answer == FieldAnswer.Value ? "" : $": {field.Answer}"))];

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
    {
        Asked[identity.FullName!] = Asked.GetValueOrDefault(identity.FullName!) + 1;
        return _types[identity.FullName!];
    }

    public FieldDefinitionModel GetField(EntityKey key) => _fields[key];

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

    private static MethodDefinitionModel Declared(EntityKey key, EntityKey type, string method)
    {
        var name = method.Split(' ', '(') is { } words && words.Contains("Equals") ? "Equals" : method;
        var signature = name != "Equals" ? MethodSignatureModel.Create(CliValueKind.I4)
            : MethodSignatureModel.Create(CliValueKind.I4, method == "Equals(I4)" ? CliValueKind.I4 : CliValueKind.ManagedReference);
        return new(key, type, name, method.StartsWith("static ", StringComparison.Ordinal), signature, 0)
        {
            IsVirtual = !method.StartsWith("nonvirtual ", StringComparison.Ordinal),
            IsNewSlot = method.StartsWith("new ", StringComparison.Ordinal),
        };
    }
}
