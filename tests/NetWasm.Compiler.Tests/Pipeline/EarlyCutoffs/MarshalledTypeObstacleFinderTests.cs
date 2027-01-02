// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class MarshalledTypeObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public struct Wire { public int Number; }
        public class Own { }
        public class Has<T> { }
        """);

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AnEditedMethodNamesATypeWithoutADescription()
    {
        Assert.Equal("Marshal's structure members can be passed [App]Own, which the program does not describe for native code",
            Find(UnitTypeCaseReason.StructMarshalling, [Type("Wire")], Type("Wire"), Type("Own")));
        Assert.Equal("Marshal's structure members can be passed [App]Wire, which the program does not describe for native code",
            Find(UnitTypeCaseReason.StructMarshalling, [Type("Own")], Type("Wire"), Type("Own")));
    }

    [Fact]
    public void OneThatIsDescribedOrThatMarshalNeverTakesIsNone()
    {
        Assert.Null(Find(UnitTypeCaseReason.StructMarshalling, [Type("Wire"), Type("Own")], Type("Wire"), Type("Own")));
        // Marshal refuses a generic type before it looks for a description.
        Assert.Null(Find(UnitTypeCaseReason.StructMarshalling, [], CliTypeIdentity.GenericInstantiation(Type("Has`1"), [Type("Own")])));
        Assert.Null(Find(UnitTypeCaseReason.StructMarshalling, []));
    }

    [Fact]
    public void AProgramThatMarshalsNoStructDescribesNone() => Assert.Null(Find(UnitTypeCaseReason.UninitializedObjects, [], Type("Own")));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new MarshalledTypeObstacleFinder(new StructMarshallingTypeFinderFactory());
        Assert.Throws<ArgumentNullException>("structures", () => new MarshalledTypeObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new StructMarshallingTypeFinderFactory().Create(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, RoundFixtures.Kept(), _program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(Edited(), null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), RoundFixtures.Kept(), null!));
    }

    // The second of two edited methods names the types.
    private string? Find(UnitTypeCaseReason listed, CliTypeIdentity[] described, params CliTypeIdentity[] named)
    {
        var (first, second) = (EditedMethodFixtures.Analysis(Method(0x06000001)), EditedMethodFixtures.Analysis(Method(0x06000002)));
        var kept = RoundFixtures.Kept(Program() with { TypeCases = [new(UnitTypeCaseReason.VirtualCall, null, []), new(listed, null, [])] });
        return new MarshalledTypeObstacleFinder(new StructMarshallingTypeFinderFactory()).Find(
            Edited(first, second with { Instructions = second.Instructions with { RuntimeTypes = [.. named] } }),
            kept with
            {
                Plans = kept.Plans with
                {
                    Numbers = ProgramNumbers.None with
                    {
                        StaticData = described.ToImmutableDictionary(static type => new StaticDataKey(StaticDataKind.StructMarshalling, type.CanonicalName), static _ => new StaticDataPlacement(8, 32)),
                    },
                },
            }, _program.Services);
    }

    private CliTypeIdentity Type(string name) =>
        CliTypeIdentity.FromDefinition(_program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name));
}
