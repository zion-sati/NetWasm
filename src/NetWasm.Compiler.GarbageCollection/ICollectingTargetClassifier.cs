// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public interface ICollectingTargetClassifier
{
    // Whether a dispatched call may collect where it runs the target.
    bool Collects(DispatchTargetModel target, RootDecisionRequest request);
}
