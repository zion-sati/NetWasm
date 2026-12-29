// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

// The builds of an app with two classes, a lambda and a method, as edits take them away and bring them back.
public sealed class OlderImageKeeperTests
{
    private const int Circle = 0x02000002, Square = 0x02000003, Lambda = 0x02000004, Run = 0x06000001;

    private static readonly (int Token, string Name)[] All = [(Circle, "Circle"), (Square, "Square"), (Lambda, "<>c"), (Run, "Run")];

    private static readonly ImmutableArray<byte>[] Files = [.. Enumerable.Range(0, 7).Select(static build => ImmutableArray.Create((byte)build, (byte)build, (byte)build))];

    private readonly OlderImageKeeper _keeper = new(new LambdaClassClassifier(), new LastFiles());

    [Fact]
    public void AnEditThatTakesNoTypeAwayKeepsNoFile()
    {
        var first = Build(1);

        Assert.Empty(Next(first, 2).OlderImages);
        Assert.Empty(Next(first, 2, Run).OlderImages);
        Assert.Empty(Next(first, 2, Lambda).OlderImages);
    }

    [Fact]
    public void TheLastFileIsKeptForTheTypesItWasTheLastToHave()
    {
        var first = Build(1);

        var image = Assert.Single(Next(first, 2, Square, Circle, Lambda, Run).OlderImages);

        Assert.Equal(("App", Fingerprint(1)), (image.Assembly, image.Content));
        Assert.Equal([Circle, Square], image.Types);
        // The very bytes the compiler has read already.
        Assert.True(Files[1] == image.Bytes);
    }

    [Fact]
    public void EachRemovalHasItsOwnFileAndLaterEditsKeepIt()
    {
        var second = Next(Build(1), 2, Circle);
        var third = Next(second, 3, Circle, Square);
        var fourth = Next(third, 4, Circle, Square);

        Assert.Equal([(Fingerprint(1), Circle), (Fingerprint(2), Square)], fourth.OlderImages.Select(static image => (image.Content, Assert.Single(image.Types))));
        // One type comes back, so its file goes and the other's stays.
        Assert.Equal(Fingerprint(2), Assert.Single(Next(fourth, 5, Square).OlderImages).Content);
    }

    [Fact]
    public void AFileGoesWithTheLastOfItsTypesThatComesBack()
    {
        var both = Next(Build(1), 2, Circle, Square);
        var one = Next(both, 3, Square);

        Assert.Equal([Square], Assert.Single(one.OlderImages).Types);
        Assert.Empty(Next(one, 4).OlderImages);
    }

    [Fact]
    public void TenRemovalsAndTheirUndoingLeaveNoFile()
    {
        var build = Build(1);
        var size = CompilationInputsFormat.Write(build).Length;
        for (var edit = 0; edit < 10; edit++)
        {
            build = Next(build, 2, Circle);
            Assert.Single(build.OlderImages);
            build = Next(build, 1);
            Assert.Equal(size, CompilationInputsFormat.Write(build).Length);
        }
    }

    [Fact]
    public void AFileThatNobodyHasIsNotKept()
    {
        var overwritten = new OlderImageKeeper(new LambdaClassClassifier(), new OverwrittenAssemblyFileReader());

        Assert.Empty(overwritten.Keep(Build(1), Build(2, Circle)));
        Assert.Empty(Next(CompilationInputs.Empty, 2, Circle).OlderImages);
    }

    // What an earlier process kept is still there.
    [Fact]
    public void AnotherProcessGoesOnWithTheFilesThatWereKept()
    {
        var read = CompilationInputsFormat.Read(CompilationInputsFormat.Write(Next(Build(1), 2, Circle)));

        var image = Assert.Single(new OlderImageKeeper(new LambdaClassClassifier(), new OverwrittenAssemblyFileReader()).Keep(read, Build(3, Circle)));

        Assert.Equal(Files[1], image.Bytes);
        Assert.Equal([Circle], image.Types);
    }

    // CoreLib and packages have no details, and another project's file does not answer for this one's.
    [Fact]
    public void EachAssemblyHasItsOwn()
    {
        var library = new AssemblyInputs("Lib", new(9, 9), null);
        var first = Build(1);
        first = new([library, .. first.Assemblies, Assembly("Other", 5, [])]);
        var next = new CompilationInputs([library, Assembly("App", 2, [Circle]), Assembly("Other", 6, [Circle])]);

        Assert.Equal([("App", Fingerprint(1)), ("Other", Fingerprint(5))], _keeper.Keep(first, next).Select(static image => (image.Assembly, image.Content)));
        Assert.Equal([("App", Fingerprint(1)), ("Other", Fingerprint(5))], _keeper.Keep(next with { OlderImages = _keeper.Keep(first, next) }, next)
            .Select(static image => (image.Assembly, image.Content)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("lambdas", () => new OlderImageKeeper(null!, new LastFiles()));
        Assert.Throws<ArgumentNullException>("files", () => new OlderImageKeeper(new LambdaClassClassifier(), null!));
        Assert.Throws<ArgumentNullException>("last", () => _keeper.Keep(null!, CompilationInputs.Empty));
        Assert.Throws<ArgumentNullException>("current", () => _keeper.Keep(Build(1), null!));
    }

    private CompilationInputs Next(CompilationInputs last, byte build, params int[] gone)
    {
        var next = Build(build, gone);
        return next with { OlderImages = _keeper.Keep(last, next) };
    }

    private static CompilationInputs Build(byte build, params int[] gone) => new([Assembly("App", build, gone)]);

    private static AssemblyInputs Assembly(string name, byte build, int[] gone) => new(name, Fingerprint(build), new(new(1, 1), FrozenDictionary<int, InputFingerprint>.Empty)
    {
        Definitions = All.ToFrozenDictionary(static definition => new DefinitionIdentity(new((ulong)definition.Token, 0), 0),
            definition => new KeptDefinition(definition.Token, definition.Name, new(1, 1)) { IsGone = gone.Contains(definition.Token) }),
    });

    private static InputFingerprint Fingerprint(byte build) => ContentFingerprint.Of(Files[build].AsSpan());

    // The compiler has them all.
    private sealed class LastFiles : ILastAssemblyFileReader
    {
        public ImmutableArray<byte>? Read(string assembly, InputFingerprint content) => Files.Single(file => ContentFingerprint.Of(file.AsSpan()) == content);
    }
}
