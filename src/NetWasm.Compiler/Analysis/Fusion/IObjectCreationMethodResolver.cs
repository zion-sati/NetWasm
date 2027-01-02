// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectCreationMethodResolver
{
    // The method a newobj creates an object of the class with, without running any of its class's code
    // (MethodInstanceModel.CreatesOnly).
    MethodInstanceModel Resolve(CliTypeIdentity type);
}
