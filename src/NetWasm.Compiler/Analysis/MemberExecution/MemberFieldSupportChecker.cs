// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class MemberFieldSupportChecker(ISupportedOwnerChecker owners, ISupportedParameterChecker values) : IMemberFieldSupportChecker
{
    private readonly ISupportedOwnerChecker _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly ISupportedParameterChecker _values = values ?? throw new ArgumentNullException(nameof(values));

    public bool Check(FieldInstanceModel field) =>
        (field.Definition.IsStatic
            ? !field.Definition.IsLiteral && !field.DeclaringType.ContainsGenericParameters
            : _owners.Check(field.DeclaringType)) &&
        _values.Check(field.FieldType);
}
