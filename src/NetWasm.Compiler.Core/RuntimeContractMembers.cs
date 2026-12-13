// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Core;

// A member the compiler's contract with the libraries it ships names: a method or field of a core library type that the
// libraries built with this compiler define exactly once. A library without it, or with two, does not match the
// compiler (one built from other sources, or an older build), so the build fails naming the type and the member, not as
// a compiler failure.
public static class RuntimeContractMembers
{
    public static T ContractMember<T>(
        this IEnumerable<T> candidates,
        Func<T, bool> matches,
        string type,
        string member,
        string? shape = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        var count = 0;
        T found = default!;
        foreach (var candidate in candidates)
        {
            if (!matches(candidate)) continue;
            if (++count > 1) break;
            found = candidate;
        }
        return count == 1
            ? found
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"{type} must define exactly one '{member}'{(shape is null ? "" : $" {shape}")}"));
    }
}
