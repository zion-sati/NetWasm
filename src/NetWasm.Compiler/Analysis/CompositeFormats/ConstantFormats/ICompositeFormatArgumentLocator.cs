// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ICompositeFormatArgumentLocator
{
    // Where each argument of the call at the index is read; null where the stack or a params array does not show it.
    CompositeFormatSources? Locate(CompositeFormatScan scan, int index, CompositeFormatCall call);
}
