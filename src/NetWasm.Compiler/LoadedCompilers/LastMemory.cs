// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The bytes that a process held, and when it left the number.</summary>
internal readonly record struct LastMemory(long Held, DateTimeOffset Written);
