// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IStringCreationMethodResolver
{
    // String's static Ctor method of the constructor's parameters. The offset names the instruction in a failure.
    MethodInstanceModel Resolve(MethodDefinitionModel constructor, int offset);
}
