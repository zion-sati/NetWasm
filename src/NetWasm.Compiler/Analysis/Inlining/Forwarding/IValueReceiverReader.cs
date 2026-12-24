// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

internal interface IValueReceiverReader
{
    // The receiver of the value type's instance method called at `call`, or null when it is not passed by address.
    ValueReceiver? Read(InliningCaller caller, int call, ManagedInliningPlan plan);
}
