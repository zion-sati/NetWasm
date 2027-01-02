// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Nothing runs a finalizer by itself in a program without a runtime: the program calls one when it deletes the object.
internal sealed class NoFinalizers : IFinalizerResolver
{
    public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType) => null;
}
