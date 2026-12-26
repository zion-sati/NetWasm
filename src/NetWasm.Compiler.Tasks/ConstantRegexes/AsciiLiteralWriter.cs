// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A literal of printable ASCII, every other character escaped, so no encoding or line ending of the file changes it.
internal sealed class AsciiLiteralWriter : ICSharpLiteralWriter
{
    public string Write(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var literal = new StringBuilder("\"");
        foreach (var character in text)
        {
            if (character is >= ' ' and <= '~' and not ('"' or '\\'))
                literal.Append(character);
            else
                literal.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
        }
        return literal.Append('"').ToString();
    }
}
