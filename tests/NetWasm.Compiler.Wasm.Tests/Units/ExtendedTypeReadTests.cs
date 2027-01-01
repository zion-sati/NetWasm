// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class ExtendedTypeReadTests
{
    [Fact]
    public void TheTypesOfEditsFollowTheListedOnes()
    {
        var (listed, added) = (CliTypeIdentity.FromStackKind(CliValueKind.I4), CliTypeIdentity.FromStackKind(CliValueKind.F8));
        IReadOnlyList<CliTypeIdentity> types = [listed];

        Assert.Equal([listed, added], new ExtendedTypeRead(new Listed(types), [added]).Read());
        Assert.Same(types, new ExtendedTypeRead(new Listed(types), []).Read());
        Assert.Throws<ArgumentNullException>("listed", () => new ExtendedTypeRead(null!, []));
    }

    private sealed class Listed(IReadOnlyList<CliTypeIdentity> types) : IWholeRead<IReadOnlyList<CliTypeIdentity>>
    {
        public IReadOnlyList<CliTypeIdentity> Read() => types;
    }
}
