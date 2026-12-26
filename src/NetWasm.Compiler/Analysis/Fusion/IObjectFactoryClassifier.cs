// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectFactoryClassifier
{
    // Whether the method returns an object it has just made, one that object replacement can take apart.
    bool Makes(MethodInstanceModel method);
}
