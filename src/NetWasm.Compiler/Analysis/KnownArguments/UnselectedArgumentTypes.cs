// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// For a compile whose copies are told no class for what they call on an argument.
internal sealed class UnselectedArgumentTypes : IExactArgumentTypeSelector
{
    public static UnselectedArgumentTypes Instance { get; } = new();

    public CliTypeIdentity? Select(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument) => null;
}
