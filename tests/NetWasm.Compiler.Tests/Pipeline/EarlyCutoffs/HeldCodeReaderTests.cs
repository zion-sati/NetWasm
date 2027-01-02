// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class HeldCodeReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("public class Plain { public static int One() => 1; public static T Same<T>(T value) => value; }");

    public void Dispose() => _program.Dispose();

    [Fact]
    public void EachMethodOfTheCasesIsReadOnce()
    {
        var (one, same) = (Method("One"), Instantiation());
        UnitMethodInstance plain = new(one.Key, []), constructed = UnitMethodInstanceCodec.Encode(same);

        Assert.True(Read(null, [plain, constructed], [constructed, new(new(one.Key.Assembly, 0x06000999), [])]).Holds(out var methods, out var obstacle), obstacle);

        Assert.Equal([new(one.Key), CompiledMethodKey.Of(same)], methods.Select(static method => method.Key));
    }

    [Fact]
    public void OneThatCannotBeReadIsAnObstacle()
    {
        Assert.False(Read("is gone", [UnitMethodInstanceCodec.Encode(Instantiation())]).Holds(out _, out var obstacle));

        Assert.Equal("Same is gone", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (reader, removed) = (new HeldCodeReader(new Held(null)), StageFixtures.Silent<IRemovedTypeFinder>());

        Assert.Throws<ArgumentNullException>("held", () => new HeldCodeReader(null!));
        Assert.Throws<ArgumentNullException>("cases", () => reader.Read(null!, removed, _program.Metadata, _program.Services));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read([], removed, null!, _program.Services));
    }

    private CutoffFinding<WrittenMethod[]> Read(string? obstacle, params UnitMethodInstance[][] cases) => new HeldCodeReader(new Held(obstacle)).Read(
        cases.Select(static methods => new UnitTypeCases(UnitTypeCaseReason.EnumTypes, null, [.. methods])), StageFixtures.Silent<IRemovedTypeFinder>(), _program.Metadata, _program.Services);

    private MethodDefinitionModel Method(string name) => _program.Metadata.Methods.Single(method => method.Key.Assembly.Name == "App" && method.Name == name);

    private MethodInstanceModel Instantiation()
    {
        var definition = Method("Same");
        return new(definition, CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(definition.DeclaringType)), [CliTypeIdentity.Primitive("i4", CliValueKind.I4)], definition.Signature);
    }

    private sealed class Held(string? obstacle) : IHeldMethodReader
    {
        private readonly Dictionary<string, MethodInstanceModel> _read = [];

        public CutoffFinding<MethodInstanceModel> Read(UnitMethodInstance held, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
        {
            var method = UnitMethodInstanceCodec.Decode(held, metadata.Methods, metadata.Fields);
            if (obstacle is not null) return CutoffFinding<MethodInstanceModel>.Blocked($"{method.Definition.Name} {obstacle}");
            return _read.TryAdd(method.CanonicalName, method) ? method : throw new InvalidOperationException("read twice");
        }
    }
}
