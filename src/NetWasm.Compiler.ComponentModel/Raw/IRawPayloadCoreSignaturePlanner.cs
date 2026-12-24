// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IRawPayloadCoreSignaturePlanner
{
    // The fixed core signature of a stream or future built-in.
    CanonicalAbiCoreSignature Plan(RawPayloadOperation operation);
}
