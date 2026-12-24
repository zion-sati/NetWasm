// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

namespace NetWasm.Compiler.Cli;

// Reads a command line as csc does. @file reads more arguments from a response
// file, one or more to a line, with double quotes grouping text that contains
// spaces and # starting a comment line. Arguments keep their quotes until an
// option's value or an input is read. An argument that starts with - is an
// option; one that starts with / is an option only when it names one, so an
// absolute path stays an input. Option names are case-insensitive.
internal sealed class NwcArgumentReader(INwcResponseFileReader responseFiles) : INwcArgumentReader
{
    // The options every command takes, besides its own. -h and --help ask for
    // help as other .NET command lines do; csc knows only -help and -?.
    public static readonly FrozenSet<string> CommonOptions =
        new[] { "nologo", "help", "?", "h", "-help" }.ToFrozenSet(StringComparer.Ordinal);

    private readonly INwcResponseFileReader _responseFiles =
        responseFiles ?? throw new ArgumentNullException(nameof(responseFiles));

    public NwcArguments Read(IReadOnlyList<string> arguments, IReadOnlySet<string> knownOptions)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(knownOptions);
        var options = ImmutableArray.CreateBuilder<NwcOption>();
        var inputs = ImmutableArray.CreateBuilder<string>();
        var errors = ImmutableArray.CreateBuilder<string>();
        foreach (var argument in arguments)
        {
            if (!argument.StartsWith('@'))
            {
                Add(argument, knownOptions, options, inputs, errors);
                continue;
            }
            var responseFile = _responseFiles.Read(argument[1..]);
            errors.AddRange(responseFile.Errors);
            foreach (var expanded in responseFile.Arguments)
            {
                Add(expanded, knownOptions, options, inputs, errors);
            }
        }
        return new(options.ToImmutable(), inputs.ToImmutable()) { Errors = errors.ToImmutable() };
    }

    private static void Add(
        string argument,
        IReadOnlySet<string> knownOptions,
        ImmutableArray<NwcOption>.Builder options,
        ImmutableArray<string>.Builder inputs,
        ImmutableArray<string>.Builder errors)
    {
        if (argument.Length > 1 && argument[0] is '-' or '/')
        {
            var option = Parse(argument);
            if (knownOptions.Contains(option.Name) || CommonOptions.Contains(option.Name))
            {
                options.Add(option);
                return;
            }
            if (argument[0] == '-')
            {
                errors.Add($"unrecognized option '{argument}'");
                return;
            }
        }
        inputs.Add(NwcQuotedText.Unquote(argument));
    }

    private static NwcOption Parse(string argument)
    {
        var body = argument[1..];
        var colon = body.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0)
        {
            return new(Name(body[..colon]), body[(colon + 1)..], argument);
        }
        return body.Length > 1 && body[^1] is '+' or '-'
            ? new(Name(body[..^1]), body[^1..], argument)
            : new(Name(body), null, argument);
    }

    private static string Name(string name) => name.ToLower(CultureInfo.InvariantCulture);
}
