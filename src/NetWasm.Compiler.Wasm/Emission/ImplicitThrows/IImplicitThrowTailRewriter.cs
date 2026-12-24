// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

internal interface IImplicitThrowTailRewriter
{
    // The body with the scan's throws moved to one block per exception kind, which calls the kind's throw function.
    FoldedBody Rewrite(byte[] body, ImplicitThrowTailScan scan,
        IReadOnlyDictionary<ManagedExceptionKind, int> throwFunctions, ImmutableArray<long> callSites);
}
