// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.FastEdits.Builds;

/// <summary>The files that a build reads besides C# sources, each as it was before the build read it.</summary>
/// <param name="Build">What tells the build from others.</param>
/// <param name="Started">Before the first file was noted.</param>
/// <param name="OwnFolder">The project's obj, which only builds write.</param>
internal sealed record InputsNote(string Build, DateTime Started, string OwnFolder, ImmutableDictionary<string, NotedInput> Files);
