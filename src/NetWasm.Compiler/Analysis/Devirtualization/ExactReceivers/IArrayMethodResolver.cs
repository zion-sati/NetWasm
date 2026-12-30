// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IArrayMethodResolver
{
    // System.Array's own method that a call of `declaration` on an array reaches, where the call names another. The call still has
    // to check that the array is not null.
    MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver);
}
