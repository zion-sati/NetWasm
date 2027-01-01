// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>How a page's module tells its host which build it opens.</summary>
/// <param name="Source">The JavaScript that declares it.</param>
/// <param name="Name">The declared constant or the value read, which is also the option of <c>openPage</c> that takes it.</param>
/// <param name="Downloads">The deployment files the module starts downloading when it loads.</param>
/// <param name="Reading">The JavaScript that reads it anew each time a page opens the program, or null when it never changes.</param>
internal sealed record PageModuleBuild(string Source, string Name, ImmutableArray<PageHostFile> Downloads, string? Reading = null);
