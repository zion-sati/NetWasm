// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IMethodValueSeeder
{
    // Adds the values a method's kind gives its nodes from somewhere its body does not show.
    void Seed(MethodInstanceModel method);
}
