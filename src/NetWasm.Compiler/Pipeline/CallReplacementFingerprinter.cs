// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Text;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CallReplacementFingerprinter : ICallReplacementFingerprinter
{
    public string Fingerprint(ImmutableArray<CallReplacement> replacements) => replacements.IsDefaultOrEmpty
        ? ""
        : Convert.ToHexString(XxHash128.Hash(Encoding.UTF8.GetBytes(string.Join('\n', replacements))));
}
