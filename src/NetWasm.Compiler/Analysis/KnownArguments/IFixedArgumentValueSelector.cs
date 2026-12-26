// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IFixedArgumentValueSelector
{
    // The value a copy of the callee is to have fixed for the argument; null where a copy gains nothing.
    KnownValue? Select(KnownValueBody body, Lazy<TypeFactBody> types, PassedArgument passed);
}
