// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether compiled code may take the types the program allocates now for all it will ever have.
public enum ProgramTypesPolicy
{
    // Yes: a dispatch tests the receiver types there are, and a type test the types that pass it.
    Closed,
    // No: a patch may add types to the running program (hot reload). Each virtual or interface call goes through its
    // declaration's one dispatch function, which a patch can replace, and each type test asks the runtime, which a
    // patch can tell of a type.
    Open,
}
