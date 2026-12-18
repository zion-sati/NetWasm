// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// Checks a constructed UnsafeAccessorTypeAttribute name's arguments as RuntimeType.MakeGenericType does
// (RuntimeTypeHandle.SatisfiesConstraints): each parameter's constraint types are instantiated with the arguments.
// The accessor's constraints, which an argument naming one of its type parameters meets them through, are read only
// for an accessor that has type parameters.
internal sealed class UnsafeAccessorGenericArgumentValidator(
    IUnsafeAccessorConstraintReader constraints,
    IUnsafeAccessorConstraintValidator validator) : IUnsafeAccessorGenericArgumentValidator
{
    private static readonly UnsafeAccessorGenericConstraints NoParameters = new([], []);

    public bool Admits(TypeDefinitionModel definition, ImmutableArray<CliTypeIdentity> arguments,
        UnsafeAccessorTypeNameScope scope)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(scope);
        var parameters = constraints.Read(definition);
        if (parameters.Length != arguments.Length)
            throw new ArgumentException("Each of the definition's generic parameters takes one argument.", nameof(arguments));
        var accessor = scope.Accessor is { } method && (scope.TypeArity > 0 || scope.MethodArity > 0)
            ? constraints.Read(method)
            : NoParameters;
        for (var index = 0; index < arguments.Length; index++)
        {
            var parameter = parameters[index];
            var required = parameter with
            {
                Types = [.. parameter.Types.Select(type => type.Substitute(arguments, []))],
            };
            if (!validator.Validate(accessor, required, arguments[index]))
                return false;
        }
        return true;
    }
}
