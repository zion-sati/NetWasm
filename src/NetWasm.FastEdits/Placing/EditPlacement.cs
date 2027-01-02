// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Placing;

/// <summary>What brings an edit to the page: large files to move, then files to write in this order.</summary>
internal sealed record EditPlacement(ImmutableArray<MovedFile> Moved, ImmutableArray<WrittenFile> Written);

internal sealed record MovedFile(string From, string To);

/// <param name="Content">Null for a file that must not be there.</param>
internal sealed record WrittenFile(string Path, byte[]? Content);
