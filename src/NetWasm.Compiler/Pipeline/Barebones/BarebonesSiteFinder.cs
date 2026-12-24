// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal sealed class BarebonesSiteFinder(
    IEnumerable<IBarebonesConstructReader> constructs,
    ILibrarySiteAttributor library) : IBarebonesSiteFinder
{
    private readonly ImmutableArray<IBarebonesConstructReader> _constructs =
        [.. constructs ?? throw new ArgumentNullException(nameof(constructs))];
    private readonly ILibrarySiteAttributor _library = library ?? throw new ArgumentNullException(nameof(library));

    public ImmutableArray<BarebonesSite> Find(ProgramReachability program, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(options);
        ImmutableArray<BarebonesSite> sites =
        [
            .. program.Program.Methods.Values.Concat(program.Program.ConstructedMethods.Values)
                .SelectMany(method => _constructs
                    .SelectMany(reader => reader.Read(method.Body, program, options))
                    .Select(construct => new BarebonesSite(method.Method, construct))),
        ];
        // Every instance of a generic method has its definition's sites.
        return [.. _library.Attribute(sites, program).DistinctBy(static site => (site.Method.Definition.Key, site.Construct))];
    }
}
