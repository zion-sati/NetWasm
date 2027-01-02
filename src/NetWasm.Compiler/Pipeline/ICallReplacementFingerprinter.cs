// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Pipeline;

internal interface ICallReplacementFingerprinter
{
    // A text that differs for lists that differ; empty for no list.
    string Fingerprint(ImmutableArray<CallReplacement> replacements);
}
