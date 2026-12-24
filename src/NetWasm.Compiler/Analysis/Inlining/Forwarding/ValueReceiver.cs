// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

// The receiver a value type's instance method takes by address: the load of a local's or argument's address the body can
// repeat instead of reading a spilled copy, or null when the address is spilled.
internal readonly record struct ValueReceiver(CilInstruction? Address);
