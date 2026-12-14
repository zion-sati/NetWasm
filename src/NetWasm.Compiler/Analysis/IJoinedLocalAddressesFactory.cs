// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IJoinedLocalAddressesFactory
{
    // The addresses a body's instructions alone take from before its joins, for the body its entry stacks describe.
    IJoinedLocalAddresses Create(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> stacks);
}
