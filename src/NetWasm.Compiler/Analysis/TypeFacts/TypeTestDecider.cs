// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// A test passes every object whose class, or a bound of it, is assignable to the target, and none of an exact class that is
// not. A bound rules a target out only where no class can be both:
//
// - two classes neither of which derives from the other, an array counting as a class derived from Array;
// - an interface and a class with no subclasses (or a value type, boxed) that does not implement it.
//
// It leaves the test where .NET's answer depends on more than those types:
//
// - an object of a class implementing IDynamicInterfaceCastable answers for the interfaces it does not implement: an
//   interface such an object was cast to says nothing of the interfaces it extends, nor of what its class implements;
// - two instantiations of one delegate type: a Func<AB> is both a Func<IA> and a Func<IB>;
// - two arrays, whose elements convert by rules of their own (an int[] is a uint[], an enum's array its underlying type's);
// - the array type arrays of a type made at run time share, whose element is in the object.
internal sealed class TypeTestDecider(
    ITypeRelationshipClassifier relationships,
    ITypeDefinitionResolver typeDefinitions,
    INullableTypeResolver nullableTypes,
    ISoleRuntimeTypeClassifier soleTypes,
    IDynamicCastableClassifier castables) : ITypeTestDecider
{
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ISoleRuntimeTypeClassifier _soleTypes = soleTypes ?? throw new ArgumentNullException(nameof(soleTypes));
    private readonly IDynamicCastableClassifier _castables = castables ?? throw new ArgumentNullException(nameof(castables));

    public TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (fact.Type.ContainsGenericParameters || target.ContainsGenericParameters ||
            SharedArrayShapes.IsShared(fact.Type) || SharedArrayShapes.IsShared(target))
        {
            return TypeTestAnswer.Unknown;
        }
        // A test of a nullable type passes its underlying type, boxed.
        var tested = _nullableTypes.Resolve(target) ?? target;
        var toInterface = IsInterface(tested);
        var fromInterface = !fact.IsExact && IsInterface(fact.Type);
        if (_relationships.Classify(fact.Type, tested).IsAssignmentCompatible)
        {
            return fromInterface && toInterface && (!fact.Type.Equals(tested) || _castables.IsCastable(fact.Type))
                ? TypeTestAnswer.Unknown
                : TypeTestAnswer.Always;
        }
        var impossible = (fact.IsExact, toInterface, fromInterface) switch
        {
            (true, true, _) => !_castables.IsCastable(fact.Type),
            (true, false, _) => true,
            (false, true, _) => false,
            (false, false, true) => (tested.IsValueType || _soleTypes.IsSole(tested)) && !Relates(tested, fact.Type) &&
                !_castables.IsCastable(tested),
            (false, false, false) => !(IsArray(fact.Type) && IsArray(tested)) && !AreVariantInstantiations(fact.Type, tested) &&
                !Relates(tested, fact.Type),
        };
        return impossible ? TypeTestAnswer.Never : TypeTestAnswer.Unknown;
    }

    private bool Relates(CliTypeIdentity candidate, CliTypeIdentity target) =>
        _relationships.Classify(candidate, target).IsAssignmentCompatible;

    private bool IsInterface(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _typeDefinitions.ResolveTypeIdentity(type).IsInterface;

    private static bool IsArray(CliTypeIdentity type) => type.Shape is CliTypeShape.SzArray or CliTypeShape.Array;

    private bool AreVariantInstantiations(CliTypeIdentity left, CliTypeIdentity right) =>
        left.Shape == CliTypeShape.GenericInstantiation && right.Shape == CliTypeShape.GenericInstantiation &&
        _typeDefinitions.ResolveTypeIdentity(left) is var definition &&
        definition.Key == _typeDefinitions.ResolveTypeIdentity(right).Key &&
        definition.GenericParameterVariances.Any(static variance => variance != CliGenericVariance.Invariant);
}
