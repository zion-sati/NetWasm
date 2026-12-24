// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// The interpolated string handlers whose hexadecimal holes are rewritten, each with its helper without and with an alignment.
internal static class InterpolatedHandlers
{
    internal static FrozenDictionary<string, (string Plain, string Aligned)> Helpers { get; } =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["System.Runtime.CompilerServices.DefaultInterpolatedStringHandler"] = ("AppendDefault", "AppendDefaultAligned"),
            ["System.Text.StringBuilder+AppendInterpolatedStringHandler"] = ("AppendBuilder", "AppendBuilderAligned"),
        }.ToFrozenDictionary(StringComparer.Ordinal);
}
