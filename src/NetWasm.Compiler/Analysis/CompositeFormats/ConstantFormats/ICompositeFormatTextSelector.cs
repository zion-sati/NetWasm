// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ICompositeFormatTextSelector
{
    // The types StringCompositeFormat.Format takes where it writes the call's text; null where only
    // TypedCompositeFormat does.
    CliTypeIdentity[]? Select(CompositeFormatCall call, ConstantFormat format, CompositeFormatArguments arguments);
}
