// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A field's native size, with how a stub or Marshal's structure members copy it, and its native alignment.
internal readonly record struct PlannedNativeField(NativeStructField Field, int Alignment);
