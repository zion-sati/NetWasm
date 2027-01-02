// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// An instantiation of a method, encoded (UnitMethodInstanceCodec): a later compile's metadata may lack the definition, so it is
/// decoded only for a definition that compile has.
/// </summary>
internal sealed record UnitMethodInstance(EntityKey Definition, byte[] Encoding);
