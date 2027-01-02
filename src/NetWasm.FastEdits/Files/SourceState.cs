// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Files;

/// <summary>A C# source as it was read last.</summary>
/// <param name="File">Its state before and after that.</param>
/// <param name="IsYoung">It was written so shortly before that it can be written again and still have the same state.</param>
internal readonly record struct SourceState(FileState File, bool IsYoung);
