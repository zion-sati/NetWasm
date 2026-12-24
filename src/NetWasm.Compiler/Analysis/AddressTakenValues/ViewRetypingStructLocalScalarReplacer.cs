// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// Splits struct locals as the replacer it decorates does, with the locals a body uses only as another struct of their
// size retyped to that struct first (StructViewLocalRetyper), so that they split as locals of it.
internal sealed class ViewRetypingStructLocalScalarReplacer(IStructViewLocalRetyper retyper, IStructLocalScalarReplacer replacer)
    : IStructLocalScalarReplacer
{
    private readonly IStructViewLocalRetyper _retyper = retyper ?? throw new ArgumentNullException(nameof(retyper));
    private readonly IStructLocalScalarReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _replacer.Rewrite(_retyper.Retype(body));
    }
}
