// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// One run-time type's entry in the validation table (DataAnnotations' ValidatedPropertyTable): the ValidationAttributes on
// the type, with those it inherits, the properties TypeDescriptor lists that carry a ValidationAttribute or a
// DisplayAttribute, in its order, and its other listed properties (Unattributed), whose names and types only
// ValidatedPropertyTable.UnattributedOf answers. Failure, where set, is why an attribute of the type cannot be built at
// compile time; the entry then throws PlatformNotSupportedException with it.
internal sealed record ValidatedTypePlan(
    CliTypeIdentity Type,
    ImmutableArray<AttributeConstructionPlan> Attributes,
    ImmutableArray<ValidatedPropertyPlan> Properties,
    ImmutableArray<UnattributedPropertyPlan> Unattributed)
{
    public string? Failure { get; init; }
}

// A property's name, its type in the type's instantiation, and its ValidationAttributes and DisplayAttribute merged over
// the name's declarations in the hierarchy. Getter reads it where it carries a ValidationAttribute, the only values
// Validator reads; it is null for a property that carries only a DisplayAttribute.
internal sealed record ValidatedPropertyPlan(
    string Name,
    CliTypeIdentity PropertyType,
    MethodInstanceModel? Getter,
    ImmutableArray<AttributeConstructionPlan> Attributes);

// A listed property that carries neither attribute: its name and its type in the type's instantiation.
internal sealed record UnattributedPropertyPlan(string Name, CliTypeIdentity PropertyType);
