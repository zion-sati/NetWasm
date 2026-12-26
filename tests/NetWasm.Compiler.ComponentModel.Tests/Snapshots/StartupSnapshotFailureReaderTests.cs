// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Snapshots;

namespace NetWasm.Compiler.ComponentModel.Tests.Snapshots;

public sealed class StartupSnapshotFailureReaderTests
{
    private readonly StartupSnapshotFailureReader _reader = new();

    [Theory]
    [InlineData("trying to eval setup\n  ...stopping (in block) since could not eval: call import: env.now\n", "",
        "call import: env.now", false)]
    [InlineData("trying to eval setup\r\n  ...stopping since could not eval: grow memory\r\n", "", "grow memory", true)]
    [InlineData("  ...partial evalling successful, but stopping since could not eval: call import: clock.now\n  ...stopping\n", "",
        "call import: clock.now", false)]
    [InlineData("  ...partial evalling successful, but stopping since could not eval: grow memory\n  ...stopping\n", "",
        "grow memory", true)]
    [InlineData("", "  ...stopping due to params\n", "stopping due to params", false)]
    [InlineData("trying to eval setup\n", "", "wasm-ctor-eval gave no reason", false)]
    public void TakesTheEvaluatorsReason(string output, string error, string reason, bool needsMemory) =>
        Assert.Equal(new StartupSnapshotFailure(reason, needsMemory), _reader.Read(new(0, output, error)));

    [Fact]
    public void RejectsAMissingResult() => Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
}
