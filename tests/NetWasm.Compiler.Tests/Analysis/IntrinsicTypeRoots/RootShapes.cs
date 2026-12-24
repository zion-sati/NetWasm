// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

// Types, and the sources and collaborators, the root contributors' tests are given.
internal static class RootShapes
{
    private static readonly AssemblyIdentity Assembly = new("Roots");

    internal static readonly CliTypeIdentity Integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    internal static readonly CliTypeIdentity Point = Named("Point", true);
    internal static readonly CliTypeIdentity Color = Named("Color", true);
    internal static readonly CliTypeIdentity Node = Named("Node", false);

    internal static CliTypeIdentity Named(string name, bool isValueType) =>
        CliTypeIdentity.Named(Assembly, "Fixture", name, isValueType);

    internal static CliTypeIdentity Array(CliTypeIdentity element) => CliTypeIdentity.SzArray(element);

    internal static IntrinsicRootSources Sources(
        RuntimeIntrinsicDemands demands, CliTypeIdentity[]? types = null, CliTypeIdentity[]? handles = null,
        CliTypeIdentity[]? allocated = null, MethodInstanceModel[]? enumValues = null) =>
        new(demands, types ?? [], handles ?? [], allocated ?? [], enumValues ?? []);

    internal static MethodInstanceModel Method(string name, params CliTypeIdentity[] arguments)
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, true,
            MethodSignatureModel.Create(CliValueKind.ManagedReference), 1);
        return new(definition, Node, [.. arguments], definition.Signature);
    }

    internal static TypeDefinitionModel Definition(string name, bool isValueType) =>
        new(new(Assembly, 0x02000001), "Fixture", name, isValueType, [], []);

    // What a contributor adds, and that it adds nothing when the demands do not ask for it.
    internal static RuntimeIntrinsicTypeRoots Contribute(IIntrinsicRootContributor contributor, IntrinsicRootSources sources)
    {
        var none = new RuntimeIntrinsicTypeRoots();
        contributor.Contribute(sources with { Demands = default }, none);
        Assert.Empty(none.RuntimeTypes.Concat(none.AllocatedTypes).Concat(none.InitializedTypes)
            .Concat(none.UninitializedObjectTypes).Concat(none.StructMarshallingTypes));
        Assert.Throws<ArgumentNullException>(() => contributor.Contribute(null!, none));
        Assert.Throws<ArgumentNullException>(() => contributor.Contribute(sources, null!));

        var roots = new RuntimeIntrinsicTypeRoots();
        contributor.Contribute(sources, roots);
        return roots;
    }
}

// Records the elements whose array types were asked for.
internal sealed class RecordedArrays : IArrayTypeRootAdder
{
    internal List<CliTypeIdentity> Elements { get; } = [];

    public void Add(CliTypeIdentity element, RuntimeIntrinsicDemands demands, RuntimeIntrinsicTypeRoots roots) => Elements.Add(element);
}

// The definitions given by type.
internal sealed class GivenDefinitions(params (CliTypeIdentity Type, TypeDefinitionModel Definition)[] definitions) : ITypeDefinitionResolver
{
    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
        definitions.Single(entry => entry.Type.Equals(identity)).Definition;
}

// The enums given by type.
internal sealed class GivenEnums(params (CliTypeIdentity Type, TypeDefinitionModel Definition)[] enums) : IEnumDefinitionReader
{
    public TypeDefinitionModel? Read(CliTypeIdentity type) =>
        enums.Where(entry => entry.Type.Equals(type)).Select(static entry => entry.Definition).FirstOrDefault();
}

// The T given for each Nullable<T>.
internal sealed class GivenNullables(params (CliTypeIdentity Nullable, CliTypeIdentity Underlying)[] nullables) : INullableTypeResolver
{
    public CliTypeIdentity? Resolve(CliTypeIdentity type) =>
        nullables.Where(entry => entry.Nullable.Equals(type)).Select(static entry => entry.Underlying).FirstOrDefault();
}
