// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class SupportedParameterChecker(ISupportedStructChecker structs) : ISupportedParameterChecker
{
    private readonly ISupportedStructChecker _structs = structs ?? throw new ArgumentNullException(nameof(structs));

    public bool Check(CliTypeIdentity type) => IsSupportedValue(type) || _structs.Check(type);

    private static bool IsSupportedValue(CliTypeIdentity type) =>
        type.StackKind is
            CliValueKind.ManagedReference or
            CliValueKind.I4 or CliValueKind.I8 or
            CliValueKind.F4 or CliValueKind.F8;
}
