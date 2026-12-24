// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class EarlyCutoffVerifier : IEarlyCutoffVerifier
{
    public void Verify(CompilerOptions options, EarlyCutoffEmission? cutoff, byte[] module)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(module);
        if (!options.VerifyCompiledUnits || cutoff?.Module is not { } patched || patched.AsSpan().SequenceEqual(module))
            return;
        throw new InvalidOperationException(
            "The early cutoff patched a module that differs from the full compile's at byte " +
            patched.AsSpan().CommonPrefixLength(module).ToString(CultureInfo.InvariantCulture) +
            $" ({cutoff.Account.TrimEnd()}).");
    }
}
