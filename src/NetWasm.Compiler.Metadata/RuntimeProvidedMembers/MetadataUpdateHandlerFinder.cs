// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// As desktop .NET's hot reload does: every handler's ClearCache and then every handler's UpdateApplication, those of an
// assembly after those of the assemblies it uses. A handler may have either.
internal sealed class MetadataUpdateHandlerFinder(IAttributeTypeNameReader names) : IMetadataUpdateHandlerFinder
{
    private const string Attribute = "System.Reflection.Metadata.MetadataUpdateHandlerAttribute";
    private static readonly string[] Actions = ["ClearCache", "UpdateApplication"];

    private readonly IAttributeTypeNameReader _names = names ?? throw new ArgumentNullException(nameof(names));

    public ImmutableArray<MethodDefinitionModel> Find(MetadataCompilationSnapshot metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var handlers = metadata.Assemblies.SelectMany(assembly => Handlers(assembly).Select(name => (Assembly: assembly, Type: name))).ToArray();
        if (handlers.Length == 0) return [];
        var types = metadata.Types.ToLookup(static type => (type.Key.Assembly, type.FullName), static type => type.Key);
        var methods = metadata.Methods.Where(static method => Actions.Contains(method.Name) && TakesTypes(method))
            .ToLookup(static method => (method.DeclaringType, method.Name));
        var order = InDependencyOrder(metadata.Assemblies);
        var ordered = handlers.OrderBy(handler => order.IndexOf(handler.Assembly.Identity.Name))
            .SelectMany(handler => types[(handler.Assembly.Identity, handler.Type)]).ToArray();
        return [.. Actions.SelectMany(action => ordered.SelectMany(handler => methods[(handler, action)]))];
    }

    private static bool TakesTypes(MethodDefinitionModel method) => method is { IsStatic: true, HasBody: true, Signature.ReturnType: CliValueKind.Void } &&
        method.Signature.ParameterSignatureTypes is [{ Shape: CliTypeShape.SzArray, ElementType.CoreLibFullName: "System.Type" }];

    // The names of the types an assembly's attributes hold. Each is the assembly's own.
    private IEnumerable<string> Handlers(ManagedAssembly assembly)
    {
        var reader = assembly.Reader;
        return reader.GetAssemblyDefinition().GetCustomAttributes().Select(reader.GetCustomAttribute)
            .Where(attribute => _names.Read(reader, attribute.Constructor) == Attribute)
            .Select(static attribute => CustomAttributeTypeNameProvider.NormalizeSerializedTypeName(
                (string)attribute.DecodeValue(new CustomAttributeTypeNameProvider()).FixedArguments[0].Value!));
    }

    private static List<string> InDependencyOrder(ImmutableArray<ManagedAssembly> assemblies)
    {
        var byName = assemblies.ToDictionary(static assembly => assembly.Identity.Name, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var assembly in assemblies) Visit(assembly);
        return order;

        void Visit(ManagedAssembly assembly)
        {
            if (!seen.Add(assembly.Identity.Name)) return;
            foreach (var reference in assembly.References)
            {
                if (byName.TryGetValue(reference, out var used)) Visit(used);
            }
            order.Add(assembly.Identity.Name);
        }
    }
}
