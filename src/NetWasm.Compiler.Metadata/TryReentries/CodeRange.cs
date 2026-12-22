// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.TryReentries;

// Code from an offset up to, not including, another.
internal readonly record struct CodeRange(int Start, int End);
