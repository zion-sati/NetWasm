// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal interface IIntrinsicTargetFinder
{
    // Whether one of a call's targets is a method that the compiler writes itself.
    bool Find(ImmutableArray<DispatchTargetModel> targets);
}
