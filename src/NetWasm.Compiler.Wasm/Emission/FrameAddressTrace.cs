// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

// The locals and arguments some address of which escapes (code the method does not see may write through it), and, by
// its offset, the ldloca or ldarga whose slot each instruction reads or writes through an address. An instruction not
// among them that goes through an address reaches memory, or a slot that escapes.
internal sealed record FrameAddressTrace(EscapingSlots Escaping, ImmutableDictionary<int, CilInstruction> Accesses);
