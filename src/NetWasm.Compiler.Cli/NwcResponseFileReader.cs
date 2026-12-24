// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;

namespace NetWasm.Compiler.Cli;

internal sealed class NwcResponseFileReader(ITextFileReader files) : INwcResponseFileReader
{
    private readonly ITextFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public NwcResponseFile Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var arguments = ImmutableArray.CreateBuilder<string>();
        var errors = ImmutableArray.CreateBuilder<string>();
        if (path.Length == 0)
        {
            errors.Add("'@' must name a response file");
            return new(arguments.ToImmutable(), errors.ToImmutable());
        }
        string text;
        try
        {
            text = _files.Read(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            errors.Add($"cannot read response file '{path}': {exception.Message}");
            return new(arguments.ToImmutable(), errors.ToImmutable());
        }
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }
            if (NwcQuotedText.Split(trimmed) is not { } split)
            {
                errors.Add($"a response file line has an unterminated quote: {trimmed}");
                continue;
            }
            foreach (var argument in split)
            {
                if (argument.StartsWith('@'))
                {
                    errors.Add($"a response file cannot name another response file: '{argument}'");
                }
                else
                {
                    arguments.Add(argument);
                }
            }
        }
        return new(arguments.ToImmutable(), errors.ToImmutable());
    }
}
