// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System.ComponentModel.DataAnnotations
{
    // The validation metadata of the program's types, in place of the reflection upstream's TypeDescriptor reads. The
    // NetWasm compiler answers every call to Of and GetValue (ValidatedPropertyTableReducer): it compares the Type with
    // each run-time type of the program that carries a ValidationAttribute on itself, a base class or one of its public
    // instance properties, and answers for that type; any other type answers null. So a program pays for the table only
    // when it reaches Validator's object or property paths or ValidationContext.DisplayName, and only for the types that
    // carry validation attributes. The bodies below run only where no compiler answered the calls. Each can return, so
    // the compiler does not take a call to it for one that never returns (and end the caller's path after it) before
    // it answers the call.
    internal static class ValidatedPropertyTable
    {
        // The type's validation attributes and its properties as TypeDescriptor lists them: the public instance properties
        // with a public getter and no index parameters, the most derived type's first, each name once.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ValidatedType? Of(Type type) =>
            type is null ? null : throw new PlatformNotSupportedException(SR.ValidatorTableNotCompiled);

        // The value of the property at index in Of(type).Properties, read from instance, which is of that exact type.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object? GetValue(Type type, object instance, int index) =>
            type is null ? null : throw new PlatformNotSupportedException(SR.ValidatorTableNotCompiled);
    }

    // A type's entry: the ValidationAttributes on the type (with those it inherits) and its properties.
    internal sealed class ValidatedType(Attribute[] attributes, ValidatedProperty[] properties)
    {
        internal Attribute[] Attributes { get; } = attributes;

        internal ValidatedProperty[] Properties { get; } = properties;
    }

    // A property's entry: its name, its type, and its ValidationAttributes and DisplayAttribute, merged over every
    // declaration of the name in the type's hierarchy as TypeDescriptor merges them.
    internal sealed class ValidatedProperty(string name, Type propertyType, Attribute[] attributes)
    {
        internal string Name { get; } = name;

        internal Type PropertyType { get; } = propertyType;

        internal Attribute[] Attributes { get; } = attributes;
    }
}
