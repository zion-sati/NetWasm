// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Edits;

/// <summary>What the C# compiler made of the sources, while the analyzers may still work.</summary>
/// <param name="Sources">With the generators as they are after it.</param>
internal sealed record StartedEdit(ProjectSources Sources, EmittedAssembly Output, Task<EditFindings> Findings);
