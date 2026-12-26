// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Marshal.SetLastSystemError(int), GetLastSystemError() and SetLastPInvokeError(int).
internal sealed record NativeLastErrorMembers(MethodInstanceModel SetLastSystemError, MethodInstanceModel GetLastSystemError,
    MethodInstanceModel SetLastPInvokeError);
