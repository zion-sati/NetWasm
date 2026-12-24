// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Cli;

// One option as csc spells it: -name, -name:value, -name+ or -name-. Name is
// lower case; Value is the text after the colon as written, quotes included,
// "+" or "-", or null. NwcOptionValues removes the quotes as it reads a value,
// so a quoted ',' or ';' stays inside one entry of a list.
internal sealed record NwcOption(string Name, string? Value, string Spelling);

internal sealed record NwcArguments(ImmutableArray<NwcOption> Options, ImmutableArray<string> Inputs)
{
    // What could not be read, in command-line order: unknown options and
    // response-file faults. csc reports them all, after its banner.
    public ImmutableArray<string> Errors { get; init; } = [];
}
