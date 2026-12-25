// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StaticData;

/// <summary>Where a piece of static data is, and the bytes it may take there.</summary>
public readonly record struct StaticDataPlacement(int Address, int Size);
