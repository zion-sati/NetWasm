// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether a type whose static constructor only stores constants in its own static fields starts with those values in
// its static data, so its constructor never runs and nothing checks that it ran.
public enum StaticPreinitializationPolicy
{
    Disabled,
    ConstantInitializers,
}
