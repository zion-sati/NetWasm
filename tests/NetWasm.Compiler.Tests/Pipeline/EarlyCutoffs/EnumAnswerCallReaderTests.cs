// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EnumAnswerCallReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("public enum Mark { One }");

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData("ToString", "Format")]
    [InlineData("Equals", null)]
    [InlineData("GetHashCode", null)]
    [InlineData("CompareTo", null)]
    public void OnlyTheTextOfAnEnumIsMadeByAMethod(string name, string? called)
    {
        var answer = Answer("Enum", name);

        Assert.Equal(called is null ? [] : [called], Reader().Read(answer)!.Select(static method => method.Definition.Name));
    }

    // A method of System.Enum with a body is one like any other.
    [Theory]
    [InlineData("Enum", ".ctor")]
    [InlineData("ValueType", "Equals")]
    [InlineData("Object", "ToString")]
    public void AnyOtherAnswerIsForTheOthers(string type, string name)
    {
        var answer = Answer(type, name);
        var others = new Others();

        Assert.Same(others.Calls, new EnumAnswerCallReader(new EnumAnswerReader(), _program.Services.Intrinsics, Helpers(), others).Read(answer));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (others, finders) = (new Others(), _program.Service<ITypeFinderFactory>());
        Assert.Throws<ArgumentNullException>("intrinsics", () => new EnumAnswerCallReader(new EnumAnswerReader(), null!, Helpers(), others));
        Assert.Throws<ArgumentNullException>("helpers", () => new EnumAnswerCallReader(new EnumAnswerReader(), _program.Services.Intrinsics, null!, others));
        Assert.Throws<ArgumentNullException>("others", () => new EnumAnswerCallReader(new EnumAnswerReader(), _program.Services.Intrinsics, Helpers(), null!));
        Assert.Throws<ArgumentNullException>("answers", () => new EnumAnswerCallReader(null!, _program.Services.Intrinsics, Helpers(), others));
        Assert.Throws<ArgumentNullException>("answers", () => new EnumAnswerCallReaderFactory(others, null!, finders));
        Assert.Throws<ArgumentNullException>("method", () => new EnumAnswerReader().Read(null!, _program.Services.Intrinsics));
        Assert.Throws<ArgumentNullException>("intrinsics", () => new EnumAnswerReader().Read(Answer("Enum", "Equals").Method, null!));
        Assert.Throws<ArgumentNullException>("answer", () => Reader().Read(null!));
        Assert.Throws<ArgumentNullException>("others", () => new EnumAnswerCallReaderFactory(null!, new EnumAnswerReader(), finders));
        Assert.Throws<ArgumentNullException>("finders", () => new EnumAnswerCallReaderFactory(others, new EnumAnswerReader(), null!));
        Assert.Throws<ArgumentNullException>("program", () => new EnumAnswerCallReaderFactory(others, new EnumAnswerReader(), finders).Create(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => new EnumAnswerCallReaderFactory(others, new EnumAnswerReader(), finders).Create(_program.Metadata, null!));
    }

    private IInPlaceAnswerCallReader Reader() => new EnumAnswerCallReaderFactory(new Others(), new EnumAnswerReader(), _program.Service<ITypeFinderFactory>()).Create(_program.Metadata, _program.Services);

    private IntrinsicHelperResolver Helpers() => new(_program.Service<ITypeFinderFactory>().Create(_program.Metadata), _program.Services.Methods);

    private DispatchTargetModel Answer(string type, string name)
    {
        var declaring = _program.Metadata.Types.Single(candidate => candidate.Namespace == "System" && candidate.Name == type && candidate.Key.Assembly.Name == CoreLibrary.Name);
        var method = declaring.Methods.Select(_program.Services.Methods.GetMethod).First(candidate => candidate.Name == name);
        return new(CliTypeIdentity.Named(new("App"), "", "Mark", true), new(method, CliTypeIdentity.FromDefinition(declaring), [], method.Signature));
    }

    private sealed class Others : IInPlaceAnswerCallReaderFactory, IInPlaceAnswerCallReader
    {
        public IReadOnlyList<MethodInstanceModel> Calls { get; } = [];

        public IInPlaceAnswerCallReader Create(MetadataCompilationSnapshot program, ProgramMetadataServices metadata) => this;

        public IReadOnlyList<MethodInstanceModel>? Read(DispatchTargetModel answer) => Calls;
    }
}
