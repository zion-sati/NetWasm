// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IStackTraceMethodClassifier
{
    // Whether a method's frames are shown in a stack trace, where these methods are compiled.
    bool IsShown(MethodDefinitionModel method, IReadOnlySet<EntityKey> compiled);
}
