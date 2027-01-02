// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// Tells whether a method is the core library's RuntimeAsync.SuspendPath, whose call marks where an await's suspension
// starts. The method's body is empty: the call's place in the caller is what it says, and outlining reads it there.
public interface ISuspendPathMarkerClassifier
{
    bool IsMarker(MethodDefinitionModel method);
}
