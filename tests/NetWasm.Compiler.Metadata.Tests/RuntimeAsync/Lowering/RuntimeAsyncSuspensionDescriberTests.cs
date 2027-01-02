// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

using static LoweringFixtures;

public sealed class RuntimeAsyncSuspensionDescriberTests
{
    // An argument and a local by their number, by which the C# compiler tells them apart; what the await itself keeps by type.
    [Fact]
    public void ListsWhatEachSuspensionKeepsAndWhere()
    {
        CilBodyLocal first = new(Integer), second = new(Integer), spill = new(Reference);
        var body = Body((CilOperation.Nop, null), (CilOperation.Nop, null), (CilOperation.Return, null));
        ImmutableArray<RuntimeAsyncSite> sites =
        [
            Site(1, 0) with { Saved = [new(Integer, 0, null), new(Integer, null, second)] },
            Site(2, 1) with { Saved = [new(Reference, null, spill)] },
        ];

        var points = new RuntimeAsyncSuspensionDescriber(new Code()).Describe(body, Plan(sites, first, second), new(Class("Frame"), [], [[1, 0], [2]]));

        var frame = Class("Frame").CanonicalName;
        Assert.Equal(
            [new SuspensionPoint(1, "before 0", $"{frame}: 1 argument 0, 0 local 1"), new SuspensionPoint(2, "before 1", $"{frame}: 2 {Reference.CanonicalName}")],
            points);
    }

    [Fact]
    public void RequiresItsArgumentsAndCollaborator()
    {
        var describer = new RuntimeAsyncSuspensionDescriber(new Code());
        var frames = new RuntimeAsyncFrameSlots(Class("Frame"), [], []);

        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSuspensionDescriber(null!));
        Assert.Throws<ArgumentNullException>(() => describer.Describe(null!, Plan([]), frames));
        Assert.Throws<ArgumentNullException>(() => describer.Describe(Body(), null!, frames));
        Assert.Throws<ArgumentNullException>(() => describer.Describe(Body(), Plan([]), null!));
    }

    private static RuntimeAsyncSitePlan Plan(ImmutableArray<RuntimeAsyncSite> sites, params CilBodyLocal[] locals) =>
        new(new(new([.. locals], [], []), ImmutableDictionary<int, CilBodyLabel>.Empty), new(sites, new Dictionary<int, RuntimeAsyncSite>()), []);

    private sealed class Code : IPrecedingCodeReader
    {
        public string Read(CilMethodBody body, int index) => $"before {index}";
    }
}
