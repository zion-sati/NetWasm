// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class ServedBuildIdentifierTests
{
    private const string From = "00112233445566778899aabbccddeeff";
    private static readonly EditedMethodPatch Nothing = new(new Dictionary<int, byte[]>(), new([], []));

    [Fact]
    public void AnEditThatWritesNothingIsTheSameBuild() => Assert.Equal(From, Identify(From, Nothing with { Content = new([4], []) }, null));

    // Whatever an edit writes, and wherever, makes another build.
    [Fact]
    public void EveryChangeOfTheModuleIsAnotherBuild()
    {
        string[] builds =
        [
            From,
            Identify(From, Nothing, new([1], [2])),
            Identify(From, Nothing, new([1], [3])),
            Identify(From, Nothing with { Bodies = new Dictionary<int, byte[]> { [1] = [2] } }, null),
            Identify(From, Nothing with { Bodies = new Dictionary<int, byte[]> { [2] = [2] } }, null),
            Identify(From, Nothing with { Bodies = new Dictionary<int, byte[]> { [1] = [3] } }, null),
            Identify(From, Nothing with { Bodies = new Dictionary<int, byte[]> { [1] = [2], [2] = [2] } }, null),
            Identify(From, Nothing with { Appended = [new([1], [2, 3])] }, null),
            Identify(From, Nothing with { Appended = [new([1, 2], [3])] }, null),
            Identify(From, Nothing with { Content = new([], [new(1, [2, 3])]) }, null),
            Identify(From, Nothing with { Content = new([], [new(1, [2]), new(2, [3])]) }, null),
            Identify(From, Nothing with { Content = new([], [new(2, [2, 3])]) }, null),
            Identify(new('0', 32), Nothing with { Content = new([], [new(2, [2, 3])]) }, null),
        ];

        Assert.Equal(builds.Length, builds.Distinct().Count());
        Assert.All(builds, static build => Assert.Matches("^[0-9a-f]{32}$", build));
    }

    [Fact]
    public void TheSameEditOfABuildIsTheSameBuild() => Assert.Equal(
        Identify(From, Nothing with { Bodies = new Dictionary<int, byte[]> { [1] = [2], [3] = [4] } }, null),
        Identify(From, Nothing with { Bodies = new Dictionary<int, byte[]> { [3] = [4], [1] = [2] } }, null));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("from", () => Identify(null!, Nothing, null));
        Assert.Throws<ArgumentNullException>("patch", () => Identify(From, null!, null));
    }

    private static string Identify(string from, EditedMethodPatch patch, BuildIdChange? symbols) =>
        new ServedBuildIdentifier().Identify(from, patch, symbols);
}
