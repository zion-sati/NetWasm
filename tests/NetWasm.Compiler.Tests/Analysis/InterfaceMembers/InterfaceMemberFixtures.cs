// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

internal static class InterfaceMemberFixtures
{
    public static readonly AssemblyIdentity Assembly = new("in-memory");
    public static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4);
    public static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("System.Int64", CliValueKind.I8);

    public static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixtures", name, false);

    public static MethodInstanceModel Method(int token, CliTypeIdentity owner, bool isAbstract = false, CliTypeIdentity? returns = null,
        CliTypeIdentity? parameter = null)
    {
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 1), "Run", true,
            new MethodSignatureModel(returns ?? Int, parameter is null ? [] : [parameter]), isAbstract ? 0 : 1)
        {
            IsAbstract = isAbstract,
        };
        return new(definition, owner, [], definition.Signature);
    }
}

// The base type of each type that has one.
internal sealed class Bases(params (CliTypeIdentity Type, CliTypeIdentity Base)[] bases) : IBaseTypeResolver
{
    public CliTypeIdentity? Resolve(CliTypeIdentity type) => bases.FirstOrDefault(entry => entry.Type.Equals(type)).Base;
}

// The interfaces each type declares; a type without an entry declares none.
internal sealed class Interfaces(params (CliTypeIdentity Type, CliTypeIdentity[] Declared)[] declared) : IImplementedInterfaceResolver
{
    public List<CliTypeIdentity> Asked { get; } = [];

    public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type)
    {
        Asked.Add(type);
        return [.. declared.FirstOrDefault(entry => entry.Type.Equals(type)).Declared ?? []];
    }
}

// The interfaces each type has, in order; a type without an entry has none.
internal sealed class Maps(params (CliTypeIdentity Type, CliTypeIdentity[] Interfaces)[] maps) : IInterfaceMapReader
{
    public ImmutableArray<CliTypeIdentity> Read(CliTypeIdentity type) =>
        [.. maps.FirstOrDefault(entry => entry.Type.Equals(type)).Interfaces ?? []];
}

// The pairs in which the first type converts to the second.
internal sealed class Conversions(params (CliTypeIdentity From, CliTypeIdentity To)[] pairs) : ITypeRelationshipClassifier
{
    public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => new(pairs.Contains((candidate, target))
        ? TypeRelationshipCharacteristics.Hierarchy | TypeRelationshipCharacteristics.GenericVariance
        : TypeRelationshipCharacteristics.None);
}

internal sealed class SettingBinder : IMethodArgumentBinder
{
    public MethodInstanceModel Bind(MethodInstanceModel method, ImmutableArray<CliTypeIdentity> methodArguments) =>
        method with { MethodArguments = methodArguments };
}

// The body each type names, and whether it is for the interface exactly or for a variant of it.
internal sealed class ExplicitBodies(params (CliTypeIdentity Type, bool Variant, MethodInstanceModel Body)[] bodies)
    : IExplicitImplementationFinder
{
    public List<(CliTypeIdentity Type, bool Variant)> Asked { get; } = [];

    public MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration, bool variant)
    {
        Asked.Add((type, variant));
        return bodies.FirstOrDefault(entry => entry.Type.Equals(type) && entry.Variant == variant).Body;
    }
}
