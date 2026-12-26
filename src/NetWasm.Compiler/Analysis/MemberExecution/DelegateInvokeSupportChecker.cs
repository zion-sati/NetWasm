// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class DelegateInvokeSupportChecker(IDelegateTypeRecognizer delegateTypes, INullableTypeResolver nullableTypes) : IDelegateInvokeSupportChecker
{
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));

    public bool Check(MethodInstanceModel method) =>
        method.Definition.Name == "Invoke" &&
        !method.Definition.IsStatic &&
        !method.DeclaringType.ContainsGenericParameters &&
        _delegateTypes.Recognize(method.DeclaringType) &&
        IsSupportedResult(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes.All(IsSupportedParameter);

    private bool IsSupportedResult(CliTypeIdentity type)
    {
        if (type.StackKind == CliValueKind.Void)
        {
            return true;
        }
        if (_nullableTypes.Resolve(type) is { } underlying)
        {
            return !type.ContainsGenericParameters && underlying.StackKind is
                CliValueKind.I4 or CliValueKind.I8 or
                CliValueKind.F4 or CliValueKind.F8 or
                CliValueKind.NativeInt or CliValueKind.V128;
        }
        return IsSupportedDynamicValue(type, allowNullable: true);
    }

    private bool IsSupportedParameter(CliTypeIdentity type)
    {
        if (type.StackKind != CliValueKind.ManagedAddress)
        {
            return IsSupportedDynamicValue(type, allowNullable: false);
        }
        return type.ElementType is { } element &&
            IsSupportedDynamicValue(element, allowNullable: false);
    }

    private bool IsSupportedDynamicValue(CliTypeIdentity type, bool allowNullable) =>
        !type.ContainsGenericParameters &&
        (type.StackKind is
            CliValueKind.ManagedReference or
            CliValueKind.I4 or CliValueKind.I8 or
            CliValueKind.F4 or CliValueKind.F8 or
            CliValueKind.NativeInt or CliValueKind.V128 or CliValueKind.ValueType) &&
        (allowNullable || _nullableTypes.Resolve(type) is null);
}
