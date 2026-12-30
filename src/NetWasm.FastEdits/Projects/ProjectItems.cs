// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.FastEdits.Projects;

/// <summary>The files that a project names.</summary>
/// <param name="Sources">Those of the C# compiler, in its order and as it gets them.</param>
/// <param name="Others">Those of which a build makes something else, with their whole paths.</param>
internal sealed record ProjectItems(ImmutableArray<string> Sources, IReadOnlySet<string> Others);
