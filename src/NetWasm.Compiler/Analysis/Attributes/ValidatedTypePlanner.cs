// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Attributes;

internal interface IValidatedTypePlanner
{
    // The type's entry, or null where neither the type nor a base carries a ValidationAttribute and none of its listed
    // properties carries a ValidationAttribute or a DisplayAttribute (or the type is not one an instance can have: open,
    // a generic definition, abstract or an interface).
    ValidatedTypePlan? Plan(CliTypeIdentity type);
}

// Strategy: what upstream's ValidationAttributeStore reads through TypeDescriptor, decided from metadata.
// - The type's attributes: its ValidationAttributes with those it inherits (TypeDescriptor.GetAttributes), as a type's
//   inherited attribute query selects them.
// - Its properties (TypeDescriptor.GetProperties): the public instance properties with a public getter and no index
//   parameters, the most derived type's first and each in metadata order, each name once (the most derived declaration).
// - A property's attributes (ReflectPropertyDescriptor.FillAttributes): those of every declaration of its name from its
//   declaring type up, the base's first, a base's only where their AttributeUsage is Inherited; then, as
//   MemberDescriptor.FilterAttributesIfNeeded keys them by TypeId, a later attribute of a type already listed takes the
//   earlier one's place, except where the type allows several (CustomValidationAttribute's TypeId is unique). Only
//   ValidationAttributes and DisplayAttribute are kept, the attributes the store reads.
// A type is in the table when it carries a ValidationAttribute or a property carries a ValidationAttribute or a
// DisplayAttribute, which ValidationContext.DisplayName reads on any type. The entry lists the properties that carry one,
// with the getter of each that carries a ValidationAttribute; the others are listed apart, by name and type only. An
// attribute that cannot be built at compile time makes the type's entry a failure rather than the build's.
internal sealed class ValidatedTypePlanner(
    IReadOnlyDictionary<EntityKey, ImmutableArray<PropertyDefinitionModel>> declaredProperties,
    IPropertyAttributeDescriptorReader propertyAttributes,
    IAttributeMatchSelector typeAttributes,
    IAttributeConstructionPlanner constructions,
    IAttributeUsageReader usages,
    IAttributeTypeFilter attributeTypes,
    IBaseTypeResolver bases,
    ITypeDefinitionResolver definitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    CliTypeIdentity validationAttribute,
    CliTypeIdentity displayAttribute) : IValidatedTypePlanner
{
    private readonly IReadOnlyDictionary<EntityKey, ImmutableArray<PropertyDefinitionModel>> _declaredProperties = declaredProperties ??
        throw new ArgumentNullException(nameof(declaredProperties));
    private readonly IPropertyAttributeDescriptorReader _propertyAttributes = propertyAttributes ??
        throw new ArgumentNullException(nameof(propertyAttributes));
    private readonly IAttributeMatchSelector _typeAttributes = typeAttributes ??
        throw new ArgumentNullException(nameof(typeAttributes));
    private readonly IAttributeConstructionPlanner _constructions = constructions ??
        throw new ArgumentNullException(nameof(constructions));
    private readonly IAttributeUsageReader _usages = usages ?? throw new ArgumentNullException(nameof(usages));
    private readonly IAttributeTypeFilter _attributeTypes = attributeTypes ??
        throw new ArgumentNullException(nameof(attributeTypes));
    private readonly IBaseTypeResolver _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly ITypeDefinitionResolver _definitions = definitions ??
        throw new ArgumentNullException(nameof(definitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly CliTypeIdentity _validationAttribute = validationAttribute ??
        throw new ArgumentNullException(nameof(validationAttribute));
    private readonly CliTypeIdentity _displayAttribute = displayAttribute ??
        throw new ArgumentNullException(nameof(displayAttribute));

    public ValidatedTypePlan? Plan(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        // The closure's run-time and allocated types are closed, so an open one is a generic definition's own type.
        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
            _definitions.ResolveTypeIdentity(type) is { IsInterface: true } or { IsAbstract: true } ||
            _definitions.ResolveTypeIdentity(type).GenericArity != type.TypeArguments.Length)
        {
            return null;
        }
        var hierarchy = new List<CliTypeIdentity>();
        for (var current = type; current is not null; current = _bases.Resolve(current))
        {
            hierarchy.Add(current);
        }
        var ownAttributes = _typeAttributes.Select(type, _validationAttribute, inherit: true, existenceOnly: false);
        var listed = Listed(hierarchy);
        var properties = listed.Select(property => (property.Declaration, property.Level,
            Attributes: Attributes(hierarchy, property.Level, property.Declaration.Name))).ToArray();
        if (ownAttributes.IsEmpty && properties.All(property => property.Attributes.Count == 0))
        {
            return null;
        }
        try
        {
            return new(type, [.. ownAttributes.Select(_constructions.Plan)],
                [.. properties.Where(property => property.Attributes.Count > 0)
                    .Select(property => Property(property.Declaration, hierarchy[property.Level],
                        [.. property.Attributes.Select(_constructions.Plan)], property.Attributes.Any(Validates)))],
                [.. properties.Where(property => property.Attributes.Count == 0)
                    .Select(property => new UnattributedPropertyPlan(property.Declaration.Name,
                        property.Declaration.PropertyType.Substitute(hierarchy[property.Level].TypeArguments)))]);
        }
        catch (CompilerException exception)
        {
            return new(type, [], [], []) { Failure = exception.Diagnostic.Message };
        }
    }

    // The properties TypeDescriptor lists, each with the index of the hierarchy level that declares it.
    private List<(PropertyDefinitionModel Declaration, int Level)> Listed(List<CliTypeIdentity> hierarchy)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var listed = new List<(PropertyDefinitionModel, int)>();
        for (var level = 0; level < hierarchy.Count; level++)
        {
            foreach (var property in Declared(hierarchy[level]))
            {
                if (property.IndexParameterTypes.IsEmpty && property.Getter is { } getter &&
                    _methods.GetMethod(getter) is { IsPublic: true, IsStatic: false } && names.Add(property.Name))
                {
                    listed.Add((property, level));
                }
            }
        }
        return listed;
    }

    // A property's attributes over the declarations of its name from its declaring level to the root, the root's first.
    private List<CustomAttributeDescriptor> Attributes(List<CliTypeIdentity> hierarchy, int declaringLevel, string name)
    {
        var merged = new List<CustomAttributeDescriptor>();
        for (var level = hierarchy.Count - 1; level >= declaringLevel; level--)
        {
            var owner = hierarchy[level];
            foreach (var declaration in Declared(owner).Where(property => property.Name == name))
            {
                foreach (var attribute in _propertyAttributes.Read(declaration.Key, new(owner.TypeArguments, [])))
                {
                    if (!Validates(attribute) && !attribute.AttributeType.Equals(_displayAttribute))
                    {
                        continue;
                    }
                    var usage = _usages.Read(attribute.AttributeType);
                    if (level != declaringLevel && !usage.Inherited)
                    {
                        continue;
                    }
                    var earlier = usage.AllowMultiple
                        ? -1
                        : merged.FindIndex(listed => listed.AttributeType.Equals(attribute.AttributeType));
                    if (earlier >= 0)
                    {
                        merged[earlier] = attribute;
                    }
                    else
                    {
                        merged.Add(attribute);
                    }
                }
            }
        }
        return merged;
    }

    private bool Validates(CustomAttributeDescriptor attribute) =>
        _attributeTypes.Matches(attribute.AttributeType, _validationAttribute);

    private ImmutableArray<PropertyDefinitionModel> Declared(CliTypeIdentity type) =>
        _declaredProperties.GetValueOrDefault(_definitions.ResolveTypeIdentity(type).Key, []);

    private ValidatedPropertyPlan Property(PropertyDefinitionModel declaration, CliTypeIdentity owner,
        ImmutableArray<AttributeConstructionPlan> attributes, bool validated)
    {
        var getter = declaration.Getter!.Value;
        return new(declaration.Name, declaration.PropertyType.Substitute(owner.TypeArguments),
            validated
                ? _methodInstances.ResolveMethodInstance(getter.Assembly, getter.MetadataToken, declaration.Name, 0,
                    new CliGenericContext(owner.TypeArguments, []))
                : null,
            attributes);
    }
}
