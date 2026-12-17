// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System.ComponentModel.DataAnnotations
{
    // The validation metadata of the program's types, in place of the reflection upstream's TypeDescriptor reads. The
    // NetWasm compiler answers every call to Of, GetValue and UnattributedOf (ValidatedPropertyTableReducer): it compares
    // the Type with each run-time type of the program that carries a ValidationAttribute on itself or a base class, or a
    // ValidationAttribute or DisplayAttribute on one of its public instance properties, and answers for that type; any
    // other type answers null. So a program pays for the table only when it reaches Validator's object or property paths
    // or ValidationContext.DisplayName, and only for the types and properties that carry those attributes: a getter is
    // read only where a property carries a ValidationAttribute, as upstream reads only those values, and the names and
    // types of the other properties only where the program reaches UnattributedOf, which TryValidateProperty and
    // ValidateProperty (and their async forms) alone call. The bodies below run only where no compiler answered the
    // calls. Each can return, so the compiler does not take a call to it for one that never returns (and end the
    // caller's path after it) before it answers the call.
    internal static class ValidatedPropertyTable
    {
        // The type's validation attributes and those of its properties that carry a ValidationAttribute or a
        // DisplayAttribute, in the order TypeDescriptor lists properties: the public instance properties with a public
        // getter and no index parameters, the most derived type's first, each name once.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ValidatedType? Of(Type type) =>
            type is null ? null : throw new PlatformNotSupportedException(SR.ValidatorTableNotCompiled);

        // The value of the property at index in Of(type).Properties, read from instance, which is of that exact type. The
        // compiler answers only for a property that carries a ValidationAttribute, the only values Validator reads; any
        // other index answers null.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object? GetValue(Type type, object instance, int index) =>
            type is null ? null : throw new PlatformNotSupportedException(SR.ValidatorTableNotCompiled);

        // The other properties TypeDescriptor lists for a type Of describes, each without attributes: the names and types
        // TryValidateProperty and ValidateProperty check a member name and its value against. Null for a type Of does not
        // describe, or one with no other property.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ValidatedProperty[]? UnattributedOf(Type type) =>
            type is null ? null : throw new PlatformNotSupportedException(SR.ValidatorTableNotCompiled);
    }

    // A type's entry: the ValidationAttributes on the type (with those it inherits) and its properties.
    internal sealed class ValidatedType(Attribute[] attributes, ValidatedProperty[] properties)
    {
        internal Attribute[] Attributes { get; } = attributes;

        internal ValidatedProperty[] Properties { get; } = properties;
    }

    // A property's entry: its name, its type, and its ValidationAttributes and DisplayAttribute, merged over every
    // declaration of the name in the type's hierarchy as TypeDescriptor merges them (none in UnattributedOf's).
    internal sealed class ValidatedProperty(string name, Type propertyType, Attribute[] attributes)
    {
        internal string Name { get; } = name;

        internal Type PropertyType { get; } = propertyType;

        internal Attribute[] Attributes { get; } = attributes;
    }
}
