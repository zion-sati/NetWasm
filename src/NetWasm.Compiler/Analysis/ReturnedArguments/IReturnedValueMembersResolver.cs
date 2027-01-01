// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IReturnedValueMembersResolver
{
    // The struct for two to four values of these types.
    ReturnedValueMembers Resolve(ImmutableArray<CliTypeIdentity> values);
}
