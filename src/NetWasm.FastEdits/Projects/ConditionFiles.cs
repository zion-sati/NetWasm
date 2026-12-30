// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Projects;

/// <summary>What a project's conditions look for. It can be another project once one of these comes or goes.</summary>
/// <param name="Awaited">What is not there. A build makes it an input like any other.</param>
/// <param name="Found">The C# files and folders that are there. Any other file is one of those that a build notes.</param>
/// <param name="AreAll">Whether these are all, and no other file of the project's changes what a new C# file is.</param>
internal sealed record ConditionFiles(ImmutableArray<string> Awaited, ImmutableArray<string> Found, bool AreAll);
