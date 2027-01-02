// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// Strategy: identify declarations that may expose a field address without an
// ldflda in a physical body. This proves absence of exposure, not reachability.
public sealed class UnsafeAccessorFieldExposureClassifier : IUnsafeAccessorFieldExposureClassifier
{
    public bool Classify(MethodDefinitionModel method, FieldInstanceModel field)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(field);
        var declaration = method.UnsafeAccessor;
        if (declaration is null || method.HasBody || !method.IsStatic || declaration.IsMalformed ||
            declaration.Kind is not ((int)UnsafeAccessorMemberKind.Field or (int)UnsafeAccessorMemberKind.StaticField) ||
            field.Definition.IsStatic != (declaration.Kind == (int)UnsafeAccessorMemberKind.StaticField))
        {
            return false;
        }
        var name = declaration.NameSpecified ? declaration.Name : method.Name;
        if (!StringComparer.Ordinal.Equals(name, field.Definition.Name) ||
            method.Signature.ParameterSignatureTypes.Length != 1)
        {
            return false;
        }
        var result = method.Signature.ReturnSignatureType.Unmodified();
        if (result.Shape != CliTypeShape.ManagedByReference)
        {
            return false;
        }
        // The descriptor intentionally does not resolve translated parameter
        // types. An unknown translated owner must not preserve a readonly proof.
        if (declaration.HasTypeTranslation)
        {
            return true;
        }
        // A type that names the owner's type parameters is written with the accessor's own there.
        if (!field.Definition.SignatureType.ContainsGenericParameters &&
            !result.ElementType!.Unmodified().Equals(field.Definition.SignatureType.Unmodified()))
        {
            return false;
        }
        var owner = method.Signature.ParameterSignatureTypes[0].Unmodified();
        if (owner.Shape == CliTypeShape.ManagedByReference)
        {
            owner = owner.ElementType!.Unmodified();
        }
        var wanted = field.DeclaringType.Unmodified();
        // Proofs are cached by field definition. Exposure of any instantiation
        // invalidates that definition's proof, regardless of which closes first.
        if (owner.Shape == CliTypeShape.GenericInstantiation)
        {
            owner = owner.ElementType!.Unmodified();
        }
        if (wanted.Shape == CliTypeShape.GenericInstantiation)
        {
            wanted = wanted.ElementType!.Unmodified();
        }
        return owner.Equals(wanted);
    }
}
