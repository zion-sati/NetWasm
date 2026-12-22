// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NetWasm.Compiler.Cli;

// The text of an argument with csc's quoting: double quotes group text, and a backslash escapes one.
internal static class NwcQuotedText
{
    // Splits one response-file line as csc does, at whitespace outside double
    // quotes, keeping the quotes. A quote after an odd number of backslashes is
    // part of the text. A line with an unterminated quote has no arguments. The
    // line is trimmed, so its last character always ends an argument.
    public static List<string>? Split(string line)
    {
        var arguments = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        var backslashes = 0;
        foreach (var character in line)
        {
            if (char.IsWhiteSpace(character) && !quoted)
            {
                if (current.Length != 0)
                {
                    arguments.Add(current.ToString());
                    current.Clear();
                }
                backslashes = 0;
                continue;
            }
            if (character == '"' && backslashes % 2 == 0)
            {
                quoted = !quoted;
            }
            backslashes = character == '\\' ? backslashes + 1 : 0;
            current.Append(character);
        }
        if (quoted)
        {
            return null;
        }
        arguments.Add(current.ToString());
        return arguments;
    }

    // Removes the quotes from text as csc does. Backslashes are literal unless
    // they precede a quote: 2n of them then are n and the quote groups, and 2n+1
    // are n and a literal quote, which is how MSBuild writes a value that ends in
    // a backslash or holds a quote.
    public static string Unquote(string text)
    {
        var result = new StringBuilder(text.Length);
        var backslashes = 0;
        foreach (var character in text)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }
            if (character == '"')
            {
                result.Append('\\', backslashes / 2);
                if (backslashes % 2 == 1)
                {
                    result.Append('"');
                }
                backslashes = 0;
                continue;
            }
            result.Append('\\', backslashes).Append(character);
            backslashes = 0;
        }
        return result.Append('\\', backslashes).ToString();
    }

    // Splits a list value at each ',' and ';' outside quotes, as csc reads
    // -reference, and unquotes the entries; empty entries are dropped.
    public static IEnumerable<string> SplitList(string text)
    {
        var entries = new List<string>();
        var start = 0;
        var quoted = false;
        var backslashes = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '"' && backslashes % 2 == 0)
            {
                quoted = !quoted;
            }
            else if (character is ',' or ';' && !quoted)
            {
                entries.Add(text[start..index]);
                start = index + 1;
            }
            backslashes = character == '\\' ? backslashes + 1 : 0;
        }
        entries.Add(text[start..]);
        return entries.Select(Unquote).Where(entry => entry.Length != 0);
    }
}
