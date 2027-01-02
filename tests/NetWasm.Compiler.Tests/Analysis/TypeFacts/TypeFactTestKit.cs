// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

// Types by name, with their definitions, and which of them is assignable to which.
internal static class TypeFactTestKit
{
    internal static readonly AssemblyIdentity Library = new("TypeFactFixture");
    internal static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    internal static readonly CliTypeIdentity Anything = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    internal static CliTypeIdentity Class(string name) => CliTypeIdentity.Named(Library, "Fixture", name, isValueType: false);

    internal static CliTypeIdentity Struct(string name) => CliTypeIdentity.Named(Library, "Fixture", name, isValueType: true);

    internal static CliTypeIdentity Generic(string name, params CliTypeIdentity[] arguments) =>
        CliTypeIdentity.GenericInstantiation(Class(name), [.. arguments]);

    // A definition for each name; a name not given is an ordinary class.
    internal sealed class Definitions(params (string Name, Func<TypeDefinitionModel, TypeDefinitionModel> Facts)[] facts) :
        ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var name = (identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity).FullName!.Split('.')[^1];
            var token = 0x02000001 + name.Aggregate(0, static (hash, character) => (hash * 31 + character) & 0xFFFF);
            var definition = new TypeDefinitionModel(new EntityKey(Library, token), "Fixture", name, identity.IsValueType, [], []);
            return facts.FirstOrDefault(fact => fact.Name == name) is { Facts: { } apply } ? apply(definition) : definition;
        }
    }

    internal static TypeDefinitionModel Sealed(TypeDefinitionModel definition) => definition with { IsSealed = true };

    internal static TypeDefinitionModel Interface(TypeDefinitionModel definition) => definition with { IsInterface = true };

    internal static Func<TypeDefinitionModel, TypeDefinitionModel> Variant(params CliGenericVariance[] variances) =>
        definition => definition with { IsSealed = true, GenericParameterVariances = [.. variances] };

    // Each type is assignable to itself and to those it is paired with.
    internal sealed class Relations(params (CliTypeIdentity Candidate, CliTypeIdentity Target)[] pairs) : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(candidate.Equals(target) || pairs.Contains((candidate, target))
                ? TypeRelationshipCharacteristics.Hierarchy
                : TypeRelationshipCharacteristics.None);
    }

    // Boxed<T> stands for a nullable T.
    internal sealed class Nullables : INullableTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) =>
            type.Shape == CliTypeShape.GenericInstantiation && type.ElementType!.FullName == "Fixture.Nullable" ? type.TypeArguments[0] : null;
    }

    internal static readonly CliTypeIdentity NullableInt = CliTypeIdentity.GenericInstantiation(Struct("Nullable"), [Int]);
}
