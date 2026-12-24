// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IReturnedArrayTypeReader
{
    // The SZ array type every return of a directly called method gives, or null.
    CliTypeIdentity? Read(MethodInstanceModel method);
}
