// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>A project's folder, and those that its builds write to, as the project names them.</summary>
internal sealed record ProjectFolders(string Project, IReadOnlyList<string> Output);
