// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Whether a call with these targets calls the shared body for its declaration, where there is one.
internal interface ISharedObjectCallClassifier
{
    bool Shares(DispatchDeclaration call, ImmutableArray<DispatchTargetModel> targets, MethodInstanceModel? body);
}
