// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// A JSType marker, such as Promise<Number>: its name and its type arguments.
internal sealed record JavaScriptMarker(string Name, ImmutableArray<JavaScriptMarker> Arguments)
{
    // A text that is no marker is a name of its own.
    public static JavaScriptMarker Parse(string text)
    {
        var position = 0;
        var marker = Read();
        return position == text.Length ? marker : new(text, []);

        JavaScriptMarker Read()
        {
            var start = position;
            while (position < text.Length && text[position] is not ('<' or ',' or '>')) position++;
            var name = text[start..position];
            var arguments = ImmutableArray.CreateBuilder<JavaScriptMarker>();
            if (position < text.Length && text[position] == '<')
            {
                do
                {
                    position++;
                    arguments.Add(Read());
                }
                while (position < text.Length && text[position] == ',');
                if (position < text.Length && text[position] == '>') position++;
            }
            return new(name, arguments.ToImmutable());
        }
    }

    // The marker as Parse reads it.
    public string Format() => Arguments.IsEmpty
        ? Name
        : $"{Name}<{string.Join(",", Arguments.Select(argument => argument.Format()))}>";
}
