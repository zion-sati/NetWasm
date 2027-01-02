// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.CompilerServices;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class AheadReaderTests
{
    [Fact]
    public void HoldsWhatTheCommandLineKeeps()
    {
        var keeper = new Keeper();
        var held = (HeldCompile)RuntimeHelpers.GetUninitializedObject(typeof(HeldCompile));
        var arguments = Arguments("-intermediatedirectory:units/");
        var reader = new AheadReader(keeper, read =>
        {
            Assert.Same(arguments, read);
            return held;
        });

        reader.Read(arguments);
        Assert.Equal(["units/"], keeper.Directories);
        Assert.Same(held, keeper.Held);

        // Without a folder nothing is kept.
        reader.Read(Arguments());
        Assert.Single(keeper.Directories);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("compiles", () => new AheadReader(null!, static _ => null));
        Assert.Throws<ArgumentNullException>("read", () => new AheadReader(new Keeper(), null!));
        Assert.Throws<ArgumentNullException>("arguments", () => new AheadReader(new Keeper(), static _ => null).Read(null!));
    }

    private static NwcArguments Arguments(params string[] more) =>
        NwcTestArguments.Read(CompileCliOptions.Names, ["App.dll", "-out:app.wasm", "-target:library", .. more]);

    private sealed class Keeper : IHeldCompileKeeper
    {
        public List<string> Directories { get; } = [];
        public HeldCompile? Held { get; private set; }

        public void Hold(string directory, Func<HeldCompile?> read)
        {
            Directories.Add(directory);
            Held = read();
        }
    }
}
