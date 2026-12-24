// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

internal interface IVirtualCallTargetFinder
{
    // The methods a call that follows a request may reach: its dispatch site's targets, or the method it binds; null when
    // emission calls through something else (a delegate's Invoke, an intrinsic).
    IEnumerable<MethodInstanceModel>? Find(ReachableProgram program, ManagedMethodBody caller, CilInstruction call);
}
