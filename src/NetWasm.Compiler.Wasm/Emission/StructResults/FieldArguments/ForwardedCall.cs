// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// The call, and the argument position among the values it takes (the receiver first), that takes a whole load as a struct
// argument passed by its fields.
internal readonly record struct ForwardedCall(int Call, int Position);
