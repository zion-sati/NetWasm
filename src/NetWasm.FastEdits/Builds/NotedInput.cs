// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Builds;

/// <param name="Digest">The SHA-256 of its content if it was written so shortly before that it can be written again and still have the same state.</param>
internal readonly record struct NotedInput(FileState State, string? Digest);
