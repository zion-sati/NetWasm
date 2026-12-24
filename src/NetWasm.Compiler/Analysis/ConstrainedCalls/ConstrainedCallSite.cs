// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// One constrained call that binds: its prefix and call, the type it is constrained to, and the implementation the call's
// method resolves to on that type.
internal sealed record ConstrainedCallSite(
    int Index,
    CilInstruction Prefix,
    CilInstruction Call,
    CliTypeIdentity ConstrainedType,
    TypeDefinitionModel ConcreteType,
    MethodDefinitionModel Declaration,
    MethodDefinitionModel Implementation,
    ImmutableArray<CliTypeIdentity> TypeArguments,
    ImmutableArray<CliTypeIdentity> MethodArguments);
