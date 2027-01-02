// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// The same for every method a patch may replace: its callers take it to collect and return (ReplaceableMethodReturnPathAnalyzer),
/// so no edit of it changes what they rely on.
/// </summary>
internal sealed class ReplaceableMethodCollectionFingerprinter(
    IReplaceableMethodClassifier methods,
    ICollectionBehaviorFingerprinter inner) : ICollectionBehaviorFingerprinter
{
    private readonly IReplaceableMethodClassifier _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICollectionBehaviorFingerprinter _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public InputFingerprint Fingerprint(ManagedMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _methods.IsReplaceable(body.Method.Definition) ? default : _inner.Fingerprint(body);
    }
}
