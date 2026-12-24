// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal sealed class UnsafeAccessorMemberBinder(IMetadataStackTypeResolver stackTypes) : IUnsafeAccessorMemberBinder
{
    private readonly IMetadataStackTypeResolver _stackTypes = stackTypes ?? throw new ArgumentNullException(nameof(stackTypes));

    public UnsafeAccessorBinding Bind(UnsafeAccessorMemberMatch match, UnsafeAccessorMemberKind kind, CliTypeIdentity owner,
        MethodInstanceModel accessor)
    {
        var closedOwner = _stackTypes.Resolve(owner, new(accessor.DeclaringType.TypeArguments, accessor.MethodArguments));
        var context = new CliGenericContext(closedOwner.TypeArguments, accessor.MethodArguments);
        return match switch
        {
            UnsafeAccessorMemberMatch.Method method => BindMethod(method.Definition),
            UnsafeAccessorMemberMatch.Field field => new UnsafeAccessorBinding.Field(new(
                field.Definition, closedOwner, _stackTypes.Resolve(field.Definition.SignatureType, context))),
            _ => throw new InvalidOperationException("The member resolver returned an invalid result."),
        };

        UnsafeAccessorBinding BindMethod(MethodDefinitionModel method)
        {
            var instance = new MethodInstanceModel(method, closedOwner, accessor.MethodArguments,
                _stackTypes.Resolve(method.Signature, context));
            return kind == UnsafeAccessorMemberKind.Constructor
                ? new UnsafeAccessorBinding.Constructor(instance)
                : new UnsafeAccessorBinding.Method(instance);
        }
    }
}
