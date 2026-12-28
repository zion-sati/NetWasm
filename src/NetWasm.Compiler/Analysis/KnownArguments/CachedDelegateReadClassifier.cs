// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal sealed class CachedDelegateReadClassifier(ICachedDelegateNestReader nests) : ICachedDelegateReadClassifier
{
    private readonly ICachedDelegateNestReader _nests = nests ?? throw new ArgumentNullException(nameof(nests));

    public bool OnlyCaches(CilOperand field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var definition = CilOperands.FieldKey(field);
        return _nests.Read(definition) is { } nest && !nest.LoadedElsewhere.Contains(definition);
    }
}
