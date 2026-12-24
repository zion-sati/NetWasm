// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstructorBlockStateFixture;

public sealed class ConstructorEscapeRecorderTests
{
    [Fact]
    public void TheObjectIsSeenInTheLastPassOnlyAndTheUnsetFieldsFail()
    {
        var failer = new Failer();
        var first = State(failures: null);
        var last = State(new bool[2]);

        new ConstructorEscapeRecorder(failer).Record(first);
        new ConstructorEscapeRecorder(failer).Record(last);

        Assert.False(first.Escaped);
        Assert.True(last.Escaped);
        Assert.Equal([first, last], failer.Failed);
    }

    [Fact]
    public void TheStateIsRequired() =>
        Assert.Throws<ArgumentNullException>("state", () => new ConstructorEscapeRecorder(new Failer()).Record(null!));

    private sealed class Failer : IUnsetFieldFailer
    {
        public List<ConstructorBlockState> Failed { get; } = [];

        public void Fail(ConstructorBlockState state) => Failed.Add(state);
    }
}
