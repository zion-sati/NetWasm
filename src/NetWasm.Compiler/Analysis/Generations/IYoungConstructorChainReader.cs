// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Generations;

internal interface IYoungConstructorChainReader
{
    // The constructor call the constructor makes with its own this before anything in it can collect, by index; none or one.
    IEnumerable<(int Index, MethodInstanceModel Target)> Read(MethodInstanceModel method, CilMethodBody body);
}
