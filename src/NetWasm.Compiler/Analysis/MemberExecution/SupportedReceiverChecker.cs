// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class SupportedReceiverChecker(
    ISupportedOwnerChecker owners,
    ISupportedParameterChecker parameters,
    INullableTypeResolver nullableTypes) : ISupportedReceiverChecker
{
    private readonly ISupportedOwnerChecker _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly ISupportedParameterChecker _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));

    public bool Check(CliTypeIdentity type) => _owners.Check(type) ||
        !type.ContainsGenericParameters && _nullableTypes.Resolve(type) is not null && _parameters.Check(type);
}
