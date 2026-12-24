// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Wit.Bindings.Cancellation;

public interface IWitSentHandleFinder
{
    // Whether a call that passes the type hands its callee a handle: an owned resource, or a stream's or future's end.
    bool Finds(CanonicalAbiType type);
}
