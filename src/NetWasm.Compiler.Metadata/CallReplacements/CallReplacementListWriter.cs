// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public sealed class CallReplacementListWriter : ICallReplacementListWriter
{
    public string Write(IEnumerable<CallReplacement> replacements)
    {
        ArgumentNullException.ThrowIfNull(replacements);
        var text = new StringBuilder(CallReplacementListFormat.Header).Append('\n');
        foreach (var (caller, offset, target) in replacements)
        {
            text.Append(Fields(caller)).Append(CallReplacementListFormat.Separator)
                .Append(offset.ToString("x", CultureInfo.InvariantCulture)).Append(CallReplacementListFormat.Separator)
                .Append(Fields(target)).Append('\n');
        }
        return text.ToString();
    }

    private static string Fields(CallReplacementMethod method) => string.Join(CallReplacementListFormat.Separator,
        method.Assembly, method.ModuleVersion.ToString("D"), method.MetadataToken.ToString("x8", CultureInfo.InvariantCulture));
}
