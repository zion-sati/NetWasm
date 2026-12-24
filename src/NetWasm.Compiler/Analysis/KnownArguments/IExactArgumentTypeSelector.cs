// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IExactArgumentTypeSelector
{
    // The class any object passed as the argument has exactly, where the callee, or one it passes it on to, compares the
    // argument's class with that one.
    CliTypeIdentity? Select(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument);
}
