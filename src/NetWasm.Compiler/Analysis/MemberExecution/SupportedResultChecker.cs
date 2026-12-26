// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// What a parameter may be, except a nullable whose value holds references: a nullable result goes through the member
// result scratch, which the collector does not read.
internal sealed class SupportedResultChecker(
    ISupportedParameterChecker parameters,
    INullableTypeResolver nullableTypes,
    IReferenceFreeStructChecker referenceFreeStructs) : ISupportedResultChecker
{
    private readonly ISupportedParameterChecker _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IReferenceFreeStructChecker _referenceFreeStructs = referenceFreeStructs ??
        throw new ArgumentNullException(nameof(referenceFreeStructs));

    public bool Check(CliTypeIdentity type) =>
        _parameters.Check(type) &&
        (_nullableTypes.Resolve(type) is not { StackKind: CliValueKind.ValueType } underlying ||
            _referenceFreeStructs.Check(underlying));
}
