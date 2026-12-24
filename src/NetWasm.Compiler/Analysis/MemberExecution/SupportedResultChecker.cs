// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class SupportedResultChecker(ISupportedParameterChecker parameters, INullableTypeResolver nullableTypes) : ISupportedResultChecker
{
    private readonly ISupportedParameterChecker _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));

    public bool Check(CliTypeIdentity type) =>
        _parameters.Check(type) ||
        type.StackKind == CliValueKind.ValueType &&
        !type.ContainsGenericParameters &&
        _nullableTypes.Resolve(type) is
        {
            StackKind:
            CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8
        };
}
