// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IArgumentTypeTestFinder
{
    // The types the callee tests the argument's value on entry for, compares its class with, or calls a virtual method of on
    // it (KnownArgumentUseKind.Receiver), as do the callees it passes the value on to, where a call may reach a copy of each (IKnownArgumentCopyClassifier); ordered by canonical name.
    ImmutableArray<CliTypeIdentity> Find(MethodInstanceModel callee, int argument);
}
