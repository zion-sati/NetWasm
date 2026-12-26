// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class CalleeKeptAddressReaderTests
{
    // The questions of two instances of one method are the same one.
    [Fact]
    public void AsksAboutTheMethodAndTheArgument()
    {
        var reader = new CalleeKeptAddressReader(new Answers(new PassedAddress(Method(2, addresses: 2), 1)));

        Assert.True(reader.Keeps(Method(2, addresses: 2), 1));
        Assert.False(reader.Keeps(Method(2, addresses: 2), 0));
        Assert.False(reader.Keeps(Method(3, addresses: 2), 1));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new CalleeKeptAddressReader(null!));
        Assert.Throws<ArgumentNullException>(() => new CalleeKeptAddressReader(new Answers()).Keeps(null!, 0));
    }

    private sealed class Answers(params PassedAddress[] affirmed) : ISpreadingAnswerReader<PassedAddress>
    {
        public bool Read(PassedAddress question) => affirmed.ToHashSet().Contains(question);
    }
}
