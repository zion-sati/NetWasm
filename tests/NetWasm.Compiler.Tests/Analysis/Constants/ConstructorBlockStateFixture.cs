// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// One block's state over two followed fields, with the failures the walk's last pass marks or without them.
internal static class ConstructorBlockStateFixture
{
    public static readonly EntityKey OwnerType = new(Assembly, 0x02000001);
    public static readonly EntityKey First = new(Assembly, 0x04000001);
    public static readonly EntityKey Second = new(Assembly, 0x04000002);
    public static readonly EntityKey Unfollowed = new(Assembly, 0x04000003);

    public static ConstructorBlockState State(bool[]? failures, bool[]? stored = null, ConstructorValue[]? stack = null) =>
        new(OwnerType, new Dictionary<EntityKey, int> { [First] = 0, [Second] = 1 }, stored ?? new bool[2], [.. stack ?? []],
            new ConstructorValue[3], failures);
}
