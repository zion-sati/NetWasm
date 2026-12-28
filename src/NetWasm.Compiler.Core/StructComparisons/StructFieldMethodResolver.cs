// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>
/// The methods are found in the core library's own metadata, and closed over the field's type or, for the comparison of a
/// nullable, over the type in it. A box of the field, which Equals(object) takes, makes its type one that any object in the
/// program can be, so a type of the core library is asked through IEquatable&lt;T&gt;, whose answer is the same there. A
/// type of the program may answer the two differently.
/// </summary>
public sealed class StructFieldMethodResolver(
    ITypeDefinitionResolver types,
    IMethodRepository methods,
    INullableTypeResolver nullables) : IStructFieldMethodResolver
{
    private const string Namespace = "System.Runtime.CompilerServices";
    private const string Name = "StructFieldComparison";

    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly INullableTypeResolver _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));

    public MethodInstanceModel Resolve(ComparedStructField field, StructComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(field);
        var library = _types.ResolveTypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)).Key.Assembly;
        var (member, argument) = (comparison, field.Answer) switch
        {
            (_, FieldAnswer.Value) => throw new ArgumentException("the field's value answers for it", nameof(field)),
            (StructComparison.Equality, FieldAnswer.InlineArray) => ("InlineArrayEquals", field.Type),
            (_, FieldAnswer.InlineArray) => ("InlineArrayHashCode", field.Type),
            (StructComparison.HashCode, _) => ("FieldHashCode", field.Type),
            (_, FieldAnswer.NullableOwnMethod) when _nullables.Resolve(field.Type)! is var inner =>
                (IsEquatable(inner, library) ? "NullableEquatableFieldEquals" : "NullableFieldEquals", inner),
            _ => (IsEquatable(field.Type, library) ? "EquatableFieldEquals" : "FieldEquals", field.Type),
        };
        var declaring = CliTypeIdentity.Named(library, Namespace, Name, isValueType: false);
        var method = _types.ResolveTypeIdentity(declaring).Methods.Select(_methods.GetMethod)
            .ContractMember(candidate => candidate.Name == member, $"{Namespace}.{Name}", member);
        ImmutableArray<CliTypeIdentity> arguments = [argument];
        return new(method, declaring, arguments, method.Signature.Substitute([], arguments));
    }

    // A method that implements an interface's is virtual: ArraySegment<T> has an Equals of its own type and no IEquatable<T>.
    private bool IsEquatable(CliTypeIdentity type, AssemblyIdentity library)
    {
        var definition = _types.ResolveTypeIdentity(type);
        ImmutableArray<CliTypeIdentity> arguments = type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [];
        return definition.Key.Assembly == library && definition.Methods.Select(_methods.GetMethod).Any(method =>
            method is { IsStatic: false, IsVirtual: true, Name: "Equals", Signature.ParameterSignatureTypes: [var other] } &&
            other.Substitute(arguments).CanonicalName == type.CanonicalName);
    }
}
