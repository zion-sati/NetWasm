// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.TestInfrastructure;

internal static class Numbers
{
    public static ProgramNumber Type(int id) => new(ProgramNumberKind.Type, id);

    public static ProgramNumber LastSubtype(int id) => new(ProgramNumberKind.LastSubtype, id);

    public static ProgramNumber TracedMethod(int id) => new(ProgramNumberKind.TracedMethod, id);

    public static ImmutableHashSet<ProgramNumber> Types(params ReadOnlySpan<int> ids)
    {
        var types = ImmutableHashSet.CreateBuilder<ProgramNumber>();
        foreach (var id in ids) types.Add(Type(id));
        return types.ToImmutable();
    }
}
