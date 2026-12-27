// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>What the development server says of itself: its process, and whether it takes modules that lack edits.</summary>
internal sealed record DevelopmentServerState(int Pid, bool LoadPatches);
