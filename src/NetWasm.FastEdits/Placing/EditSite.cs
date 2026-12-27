// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Placing;

/// <summary>Where the last build put the files that an edit changes, and those that it must not change.</summary>
/// <param name="CoreModule">The module that nwc writes. What belongs to an edit is beside it.</param>
/// <param name="Module">The module that the site serves, with the same files beside it.</param>
/// <param name="ModuleSitePath">The path it is served at.</param>
/// <param name="TypeSymbols">Null if the program has none, as for the method symbols.</param>
/// <param name="Startup">The list of the files that a page opens a program with.</param>
/// <param name="Record">What a page reads of the newest build.</param>
internal sealed record EditSite(
    string CoreModule,
    string InteropManifest,
    string CompilerMetadata,
    string Module,
    string ModuleSitePath,
    string? TypeSymbols,
    string? MethodSymbols,
    string Startup,
    string Record,
    string RecordSitePath);
