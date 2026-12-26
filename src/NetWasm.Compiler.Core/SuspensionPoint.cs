// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

/// <summary>
/// A place where a call of an async method or an iterator can wait and go on later: the state that names it, the code that
/// leads to it, and what the waiting call keeps, by where it keeps it.
/// </summary>
public readonly record struct SuspensionPoint(int State, string Place, string Kept);
