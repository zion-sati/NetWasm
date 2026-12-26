// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

internal sealed class ManagedExceptionObjectProvider(
    ManagedLayoutSnapshot snapshot) : IManagedExceptionObjectProvider
{
    private readonly ManagedLayoutSnapshot _snapshot = snapshot ??
        throw new ArgumentNullException(nameof(snapshot));

    public ProgramNumber GetExceptionObject(ManagedExceptionKind kind) =>
        _snapshot.StaticData.ExceptionObjects.TryGetValue(kind, out var address)
            ? new(ProgramNumberKind.ExceptionObject, address)
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"implicit exception object '{kind}' was not generated"));
}
