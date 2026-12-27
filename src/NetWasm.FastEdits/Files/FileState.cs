// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits.Files;

/// <summary>What tells that a file was written.</summary>
internal readonly record struct FileState(long Size, DateTime Written);
