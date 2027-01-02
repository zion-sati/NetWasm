// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal static class CachedDelegateFieldOwner
{
    // The type arguments of the type an operand names a field of; none for a type that is not generic.
    public static ImmutableArray<CliTypeIdentity> Arguments(CilOperand field) =>
        field is CilOperand.FieldInstance { Value.DeclaringType: { Shape: CliTypeShape.GenericInstantiation, TypeArguments: var arguments } } ? arguments : [];
}
