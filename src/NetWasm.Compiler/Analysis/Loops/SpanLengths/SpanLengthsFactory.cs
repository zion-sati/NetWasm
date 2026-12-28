// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.SpanLengths;

internal sealed class SpanLengthsFactory(ISpanStoreReader stores, IBranchTargetFinder targets, IAddressTakenVariableFinder addresses) : ISpanLengthsFactory
{
    private readonly ISpanStoreReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IBranchTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IAddressTakenVariableFinder _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public ISpanLengths Create(CilMethodBody method) => new SpanLengths(method, _stores, _targets, _addresses);
}
