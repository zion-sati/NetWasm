// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Delegates;

internal interface IDelegateInvokeResolver
{
    // The one instance method named Invoke of a closed type; null for any other type, the delegates' base classes included.
    MethodInstanceModel? Resolve(CliTypeIdentity type);
}
