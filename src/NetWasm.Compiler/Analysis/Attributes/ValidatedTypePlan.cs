// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// One run-time type's entry in the validation table (DataAnnotations' ValidatedPropertyTable): the ValidationAttributes on
// the type, with those it inherits, and its properties as TypeDescriptor lists them. Failure, where set, is why an
// attribute of the type cannot be built at compile time; the entry then throws PlatformNotSupportedException with it.
internal sealed record ValidatedTypePlan(
    CliTypeIdentity Type,
    ImmutableArray<AttributeConstructionPlan> Attributes,
    ImmutableArray<ValidatedPropertyPlan> Properties)
{
    public string? Failure { get; init; }
}

// A property's name, its type in the type's instantiation, the getter that reads it, and its ValidationAttributes and
// DisplayAttribute merged over the name's declarations in the hierarchy.
internal sealed record ValidatedPropertyPlan(
    string Name,
    CliTypeIdentity PropertyType,
    MethodInstanceModel Getter,
    ImmutableArray<AttributeConstructionPlan> Attributes);
