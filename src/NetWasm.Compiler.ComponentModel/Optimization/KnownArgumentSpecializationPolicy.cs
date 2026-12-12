// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether a direct call that passes a value the compiler knows (null, an object of an exact class) to a method that
// profits from it calls a copy of the method with that value fixed.
public enum KnownArgumentSpecializationPolicy
{
    Disabled,
    Copies,
}
