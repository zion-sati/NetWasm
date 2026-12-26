// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.CallReplacements;

// What a replaced instruction does: calls the method of the token, or constructs an object with it.
internal readonly record struct ReplacedCall(int MethodToken, bool Constructs);
