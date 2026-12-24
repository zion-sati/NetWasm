// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Names a site by its source line, or by its IL offset where the assembly has no symbols.
internal sealed class BarebonesSiteFormatter(IStackTraceSourceLocationReader sourceLocations) : IBarebonesSiteFormatter
{
    private readonly IStackTraceSourceLocationReader _sourceLocations =
        sourceLocations ?? throw new ArgumentNullException(nameof(sourceLocations));

    public ImmutableArray<string> Format(
        ImmutableArray<BarebonesSite> sites,
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(options);
        // The lines are read for the message whether or not the program carries stack traces.
        var locations = _sourceLocations.Read(metadata, options with { EmitStackTrace = true });
        return
        [
            .. sites.Select(site => (Site: site, Method: symbols.Format(site.Method.Definition)))
                .OrderBy(static named => named.Method, StringComparer.Ordinal)
                .ThenBy(static named => named.Site.Construct.SourceOffset)
                .Select(named => string.Create(CultureInfo.InvariantCulture,
                    $"{named.Method} ({Position(named.Site, locations)}): {named.Site.Construct.Description}")),
        ];
    }

    // The line of the last visible sequence point at or before the site.
    private static string Position(
        BarebonesSite site, IReadOnlyDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> locations)
    {
        var offset = site.Construct.SourceOffset;
        var location = locations.GetValueOrDefault(site.Method.Definition.Key, [])
            .LastOrDefault(location => location.Offset <= offset && location.Document is not null);
        return location is null
            ? string.Create(CultureInfo.InvariantCulture, $"IL_{offset:x4}")
            : string.Create(CultureInfo.InvariantCulture, $"{location.Document}:{location.StartLine}");
    }
}
