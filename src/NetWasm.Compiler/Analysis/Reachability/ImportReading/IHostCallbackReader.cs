// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IHostCallbackReader
{
    // Adds the delegate parameters the host calls back through, and what passing their arguments needs.
    void Read(MethodDefinitionModel method, ReachabilityRequirements into);
}
