// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ICompositeFormatArgumentTyper
{
    // What the rewritten call passes for each argument of the format.
    CompositeFormatArguments Type(
        CompositeFormatScan scan,
        CompositeFormatSources sources,
        ConstantFormat format,
        Lazy<ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>> declared);
}
