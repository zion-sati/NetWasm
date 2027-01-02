// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// The exceptions an instruction's proofs say it cannot throw: the checks the optimizer removed. Each set but the empty
// one has a throw function in a module that verifies its proofs (FunctionIndexMap.FirstRuledOutThrow).
[Flags]
internal enum RuledOutExceptions
{
    None = 0,
    NullReference = 1,
    IndexOutOfRange = 2,
    DivideByZero = 4,
    Overflow = 8,
    ArrayTypeMismatch = 16,
    All = NullReference | IndexOutOfRange | DivideByZero | Overflow | ArrayTypeMismatch,
}
