// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The next edit has to know them too: nothing may have run the constructor yet when it changes one.
internal sealed class GivenStaticConstructorJoiner(IGivenStaticConstructorReader constructors) : IGivenStaticConstructorJoiner
{
    private readonly IGivenStaticConstructorReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));

    public KeptCompilation Join(KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        return kept.Facts.PatchLedger is not { } ledger ? kept : kept with
        {
            Facts = kept.Facts with { PatchLedger = ledger with { StaticConstructors = _constructors.Read(request.Inputs, ledger.StaticConstructors, metadata) } },
        };
    }
}
