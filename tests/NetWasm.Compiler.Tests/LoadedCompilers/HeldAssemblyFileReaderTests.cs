// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class HeldAssemblyFileReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("public sealed class Plain;");
    private readonly HeldAssemblies _last = new();
    private readonly ManagedAssembly _app;

    public HeldAssemblyFileReaderTests()
    {
        foreach (var assembly in _program.Metadata.Assemblies)
            _last.ByPath[assembly.Identity.Name + ".dll"] = new(assembly, AssignedDefinitions.Image, ImmutableDictionary<string, string>.Empty, null, []);
        _app = _program.Metadata.Assemblies.Single(static assembly => assembly.Identity.Name == "App");
    }

    public void Dispose() => _program.Dispose();

    // The compiler has them already, so they are no copy.
    [Fact]
    public void TheBytesAreThoseOfTheAssemblyThatIsHeld()
    {
        var bytes = new HeldAssemblyFileReader(_last).Read("App", ContentFingerprint.Of(_app.Image));

        Assert.True(_app.Bytes == bytes);
    }

    [Fact]
    public void AnotherBuildsFileIsNotTheOne()
    {
        var content = ContentFingerprint.Of(_app.Image);

        Assert.Null(new HeldAssemblyFileReader(_last).Read("App", new(content.First, content.Second + 1)));
        Assert.Null(new HeldAssemblyFileReader(_last).Read("Other", content));
        Assert.Null(new HeldAssemblyFileReader(new()).Read("App", content));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("last", () => new HeldAssemblyFileReader(null!));
        Assert.Throws<ArgumentNullException>("assembly", () => new HeldAssemblyFileReader(_last).Read(null!, new(1, 2)));
    }
}
