// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal interface IIntrinsicDemandReader
{
    // The demands with what one reachable method's call to a runtime intrinsic adds to them.
    RuntimeIntrinsicDemands Read(RuntimeIntrinsicDemands demands, MethodInstanceModel method, RuntimeIntrinsic? intrinsic);
}
