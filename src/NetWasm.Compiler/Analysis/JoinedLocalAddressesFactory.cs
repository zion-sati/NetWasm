// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class JoinedLocalAddressesFactory(IMethodBodyValueOriginAnalysis origins) : IJoinedLocalAddressesFactory
{
    private readonly IMethodBodyValueOriginAnalysis _origins =
        origins ?? throw new ArgumentNullException(nameof(origins));

    public IJoinedLocalAddresses Create(
        CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> stacks) =>
        new JoinedLocalAddresses(body, stacks, _origins);
}
