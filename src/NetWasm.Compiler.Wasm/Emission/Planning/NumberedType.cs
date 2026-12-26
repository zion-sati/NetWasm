// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>A type with its number in this compile. Plans hold numbers; a compiled method asks again by the type.</summary>
internal readonly record struct NumberedType(CliTypeIdentity Type, ProgramNumber Number);
