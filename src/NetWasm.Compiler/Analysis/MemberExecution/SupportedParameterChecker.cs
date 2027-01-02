// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class SupportedParameterChecker(ISupportedStructChecker structs, INullableTypeResolver nullableTypes) : ISupportedParameterChecker
{
    private readonly ISupportedStructChecker _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));

    public bool Check(CliTypeIdentity type) =>
        type.StackKind == CliValueKind.ValueType && !type.ContainsGenericParameters &&
            _nullableTypes.Resolve(type) is { } underlying
            ? IsSupported(underlying)
            : IsSupported(type);

    private bool IsSupported(CliTypeIdentity type) =>
        type.StackKind is
            CliValueKind.ManagedReference or
            CliValueKind.I4 or CliValueKind.I8 or
            CliValueKind.F4 or CliValueKind.F8 ||
        // A pointer has a native integer's kind, and a tree holds no pointer.
        type.StackKind == CliValueKind.NativeInt && type.Shape is not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer) ||
        type.StackKind == CliValueKind.V128 && !type.ContainsGenericParameters ||
        _structs.Check(type);
}
