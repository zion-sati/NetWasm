// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// Splits struct locals as the replacer it decorates does, with the struct locals that only carry one value to the
// read after their store forwarded first (StructTemporaryForwarder), so that the replacer sees neither them nor the
// copies through them.
internal sealed class TemporaryForwardingStructLocalScalarReplacer(
    IStructTemporaryForwarder forwarder,
    IStructLocalScalarReplacer replacer) : IStructLocalScalarReplacer
{
    private readonly IStructTemporaryForwarder _forwarder = forwarder ?? throw new ArgumentNullException(nameof(forwarder));
    private readonly IStructLocalScalarReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _replacer.Rewrite(_forwarder.Forward(body));
    }
}
