// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IExactTargetResolver
{
    // The implementation a call of `declaration` on an exact `receiver` reaches, where it can be called directly.
    MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver);
}
