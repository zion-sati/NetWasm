// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ILanePreservationClassifier
{
    // Whether the instruction can neither collect, nor run other code that could take the lanes: no call, allocation,
    // throw or class constructor (a static field access may run one), only locals, arguments, constants, instance fields
    // and arithmetic.
    bool Preserves(CilOperation operation);
}
