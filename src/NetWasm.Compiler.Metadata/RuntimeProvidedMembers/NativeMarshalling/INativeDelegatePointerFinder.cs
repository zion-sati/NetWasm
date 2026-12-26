// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The field of the object behind a delegate over a native function that holds the function's pointer.
internal interface INativeDelegatePointerFinder
{
    FieldInstanceModel Find();
}
