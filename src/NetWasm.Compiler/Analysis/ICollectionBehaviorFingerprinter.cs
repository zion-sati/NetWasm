// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal interface ICollectionBehaviorFingerprinter
{
    // What a method's callers rely on of when it collects.
    InputFingerprint Fingerprint(ManagedMethodBody body);
}
