// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Hosting;

/// <summary>What the development server says. Nothing is named: all paths come from the build's note.</summary>
internal enum ServerMessage
{
    /// <summary>A build ended well.</summary>
    Load,

    /// <summary>A C# file has another time or size.</summary>
    Changed,

    /// <summary>The C# files are others: one is there that no build knew.</summary>
    Files,
}
