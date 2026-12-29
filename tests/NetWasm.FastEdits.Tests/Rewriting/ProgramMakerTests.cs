// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Tests.Rewriting;

public sealed class ProgramMakerTests : IQuickRewriter, IXamlTaskRunner, IRewrittenAssemblyReader
{
    private static readonly EditBuild Build = new("", ImmutableDictionary<string, FileState>.Empty, "App", new("", [], "", ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", ""));
    private static readonly XamlTask Xaml = new("", ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, ImmutableArray<string>>.Empty);
    private static readonly EmittedAssembly Output = new([1], [], []);
    private static readonly EmittedAssembly Quick = new([2], [], []);
    private static readonly EmittedAssembly Made = new([3], [], []);
    private static readonly RewrittenAssembly Last = new(Output, null!, Output, false, [], null!);
    private static readonly RewrittenAssembly Next = Last with { Output = Made };

    private readonly List<string> _asked = [];
    private readonly ProgramMaker _maker;
    private Exception? _refusal;
    private Exception? _failure;

    public ProgramMakerTests() => _maker = new(this, this, this);

    EmittedAssembly IQuickRewriter.Rewrite(RewrittenAssembly last, EmittedAssembly source)
    {
        Assert.Same(Last, last);
        Assert.Same(Output, source);
        _asked.Add("quick");
        return _refusal is null ? Quick : throw _refusal;
    }

    EmittedAssembly IXamlTaskRunner.Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
    {
        Assert.Same(Build, build);
        Assert.Same(Xaml, task);
        Assert.Same(Output, source);
        cancellationToken.ThrowIfCancellationRequested();
        _asked.Add("task");
        return _failure is null ? Made : throw _failure;
    }

    RewrittenAssembly IRewrittenAssemblyReader.Read(EmittedAssembly source, EmittedAssembly result)
    {
        Assert.Same(Output, source);
        Assert.Same(Made, result);
        return Next;
    }

    private MadeProgram Make(XamlTask? task, CancellationToken? stop = null) => _maker.Make(Build, task, Last, Output, stop ?? TestContext.Current.CancellationToken);

    [Fact]
    public void WithoutAStepTheOutputIsTheProgram()
    {
        Assert.Equal(new(Output, Last), Make(null));
        Assert.Empty(_asked);
    }

    [Fact]
    public void TheQuickWayComesFirst()
    {
        Assert.Equal(new(Quick, Last), Make(Xaml));
        Assert.Equal(["quick"], _asked);
    }

    [Fact]
    public void TheTaskMakesWhatTheQuickWayLeaves()
    {
        _refusal = new BuildNeededException("a definition");

        Assert.Equal(new(Made, Next), Make(Xaml));
        Assert.Equal(["quick", "task"], _asked);
    }

    // Fast edits go on after the build.
    [Fact]
    public void AnErrorOfTheTaskNeedsABuild()
    {
        (_refusal, _failure) = (new BuildNeededException("a definition"), new NoFastEditsException("no such type"));

        Assert.Equal("no such type", Assert.Throws<BuildNeededException>(() => Make(Xaml)).Message);
    }

    [Fact]
    public async Task StopsWithTheEdit()
    {
        _refusal = new BuildNeededException("a definition");
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        Assert.ThrowsAny<OperationCanceledException>(() => Make(Xaml, stop.Token));
    }

    [Fact]
    public void AnyOtherFailureOfTheQuickWayIsOne()
    {
        _refusal = new InvalidOperationException("damaged");

        Assert.Same(_refusal, Assert.Throws<InvalidOperationException>(() => Make(Xaml)));
        Assert.Equal(["quick"], _asked);
    }

    [Fact]
    public void NeedsWhatItWorksWith()
    {
        Assert.Throws<ArgumentNullException>("build", () => _maker.Make(null!, null, Last, Output, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("last", () => _maker.Make(Build, null, null!, Output, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("output", () => _maker.Make(Build, null, Last, null!, TestContext.Current.CancellationToken));
    }
}
