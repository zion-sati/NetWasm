// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class SupportedOwnerChecker(ISupportedStructChecker structs) : ISupportedOwnerChecker
{
    private readonly ISupportedStructChecker _structs = structs ?? throw new ArgumentNullException(nameof(structs));

    public bool Check(CliTypeIdentity type) =>
        !type.ContainsGenericParameters &&
        (!type.IsValueType || type.StackKind != CliValueKind.ValueType || _structs.Check(type));
}
