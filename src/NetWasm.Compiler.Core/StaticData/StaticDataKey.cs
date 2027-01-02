// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StaticData;

/// <summary>A piece of a program's static data: its kind, and its name, which no other of the kind has unless it holds the same.</summary>
public readonly record struct StaticDataKey(StaticDataKind Kind, string Name);
