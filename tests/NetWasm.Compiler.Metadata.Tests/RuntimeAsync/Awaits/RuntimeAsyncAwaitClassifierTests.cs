// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Awaits;

public sealed class RuntimeAsyncAwaitClassifierTests
{
    private static readonly EntityKey Helpers = Key(0x02000099);
    private readonly HashSet<int> _targets = [];
    private readonly Finder _direct = new();
    private readonly Finder _virtual = new();
    private readonly Finder _tasks = new();
    private readonly Dictionary<IAwaitedCallFinder, ConfiguredCall> _configured = [];

    private static (CilOperation, CilOperand?) Await(string name = "Await", CliTypeIdentity? argument = null, EntityKey? declaring = null)
    {
        var method = With(Method(name, parameters: [Task()]), definition => definition with { DeclaringType = declaring ?? Helpers });
        return (CilOperation.Call, new CilOperand.MethodInstance(new(method.Definition, method.DeclaringType, argument is null ? [] : [argument], method.Signature)));
    }

    private ImmutableArray<RuntimeAsyncAwait> Classify(params (CilOperation, CilOperand?)[] steps) =>
        new RuntimeAsyncAwaitClassifier(new Arrivals(_targets), new Locals(), new Configured(_configured), _direct, _virtual, _tasks)
            .Classify(Body(steps), Helpers);

    [Fact]
    public void OnlyAnAsyncHelpersCallIsAnAwait()
    {
        var awaits = Classify((CilOperation.Nop, null), Await(declaring: Key(0x02000001)), Await());

        var awaited = Assert.Single(awaits);
        Assert.Equal((2, Task(), false), (awaited.Index, awaited.Awaited, awaited.IsAwaiter));
    }

    [Theory]
    [InlineData("AwaitAwaiter")]
    [InlineData("UnsafeAwaitAwaiter")]
    public void AnAwaiterIsALeafOfItsOwnType(string name)
    {
        _direct.Offset = _virtual.Offset = 0;
        _configured[_direct] = _configured[_virtual] = _configured[_tasks] = new(0, [1], true, Task());

        var awaited = Assert.Single(Classify((CilOperation.Nop, null), Await(name, Struct("Awaiter"))));

        Assert.Equal((Struct("Awaiter"), true, null, null, null), (awaited.Awaited, awaited.IsAwaiter, awaited.DirectCallOffset, awaited.VirtualCallOffset, awaited.FusedTask));
        Assert.Empty(awaited.Dropped);
    }

    // The direct call goes before the virtual one, and each through ConfigureAwait before the plain one.
    [Theory]
    [InlineData("direct", 7, null)]
    [InlineData("configured direct", 3, null)]
    [InlineData("virtual", null, 8)]
    [InlineData("configured virtual", null, 4)]
    [InlineData("configured leaf", null, null)]
    [InlineData("leaf", null, null)]
    public void AnAwaitTakesTheFirstCallThatFits(string kind, int? direct, int? virtualCall)
    {
        if (kind.EndsWith("direct", StringComparison.Ordinal)) _direct.Offset = 7;
        if (!kind.EndsWith("leaf", StringComparison.Ordinal)) _virtual.Offset = 8;
        if (kind == "configured direct") _configured[_direct] = new(3, [30], true, ValueTask());
        if (kind is "configured direct" or "configured virtual") _configured[_virtual] = new(4, [40], true, ValueTask());
        if (kind != "leaf") _configured[_tasks] = new(5, [50], true, ValueTask());

        var awaited = Assert.Single(Classify((CilOperation.Nop, null), Await()));

        Assert.Equal((direct, virtualCall), (awaited.DirectCallOffset, awaited.VirtualCallOffset));
        var fused = kind.StartsWith("configured", StringComparison.Ordinal);
        Assert.Equal((fused, fused ? ValueTask() : null), (awaited.ContinuesAnywhere, awaited.FusedTask));
        Assert.Equal(kind switch { "configured direct" => [30], "configured virtual" => [40], "configured leaf" => [50], _ => Array.Empty<int>() }, awaited.Dropped);
    }

    // An await control enters, or one with nothing before it, takes no plain call.
    [Fact]
    public void AnEnteredAwaitIsALeaf()
    {
        _direct.Offset = _virtual.Offset = 0;
        _targets.Add(2);

        var awaits = Classify(Await(), (CilOperation.Nop, null), Await());

        Assert.Equal([(null, null), (null, null)], awaits.Select(awaited => (awaited.DirectCallOffset, awaited.VirtualCallOffset)));
    }

    [Fact]
    public void ItsPartsAndABodyAreRequired()
    {
        var (arrivals, locals, configured) = (new Arrivals([]), new Locals(), new Configured([]));
        Assert.Throws<ArgumentNullException>("body", () => RuntimeAsyncAwaitClassifierFactory.Create().Classify(null!, Helpers));
        Assert.Throws<ArgumentNullException>("arrivals", () => new RuntimeAsyncAwaitClassifier(null!, locals, configured, _direct, _virtual, _tasks));
    }

    private sealed class Finder : IAwaitedCallFinder
    {
        public int? Offset { get; set; }
        public int? Find(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity awaited) => Offset;
    }

    private sealed class Configured(Dictionary<IAwaitedCallFinder, ConfiguredCall> found) : IConfiguredCallFinder
    {
        public ConfiguredCall? Find(ImmutableArray<CilInstruction> instructions, int index, HashSet<int> targets, bool[] configuringLocals, IAwaitedCallFinder calls) =>
            found.GetValueOrDefault(calls);
    }

    private sealed class Arrivals(HashSet<int> targets) : IArrivalOffsetFinder
    {
        public HashSet<int> Find(CilMethodBody body) => targets;
    }

    private sealed class Locals : IConfiguringLocalFinder
    {
        public bool[] Find(CilMethodBody body) => [];
    }
}
