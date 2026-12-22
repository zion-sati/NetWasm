// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ICompositeFormatCallWriter
{
    // Rewrites the call at the index and the instructions that fed it.
    void Write(
        ImmutableArray<CilInstruction>.Builder instructions,
        int index,
        CompositeFormatCall call,
        CompositeFormatSources sources,
        ConstantFormat format,
        CompositeFormatArguments arguments,
        CliTypeIdentity[]? texts);
}
