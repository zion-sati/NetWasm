// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>What the development server says of itself.</summary>
/// <param name="Pid">Its process.</param>
/// <param name="LoadPatches">Whether it takes modules that lack edits.</param>
/// <param name="Edits">Whether it looks after the C# files.</param>
/// <param name="Owner">The process whose session it is, such as <c>dotnet watch</c>. It ends with that one.</param>
internal sealed record DevelopmentServerState(int Pid, bool LoadPatches, bool Edits = false, int Owner = 0);
