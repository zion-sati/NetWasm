// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

// What the finder knows of a value on the stack.
internal enum YoungValue
{
    Other,
    Young,
    Null,
}
