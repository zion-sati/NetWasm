// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A segment's place in a manifest being written.</summary>
internal readonly record struct UnitManifestSegment(int Sequence, int UnitsAtWrite, long Length);
