// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>
/// A method stack traces show, an instance of a generic one by its canonical name too, and its number in this compile; the
/// number is none for a method they do not show.
/// </summary>
internal readonly record struct TracedMethod(EntityKey Definition, string? Constructed, ProgramNumber Number);
