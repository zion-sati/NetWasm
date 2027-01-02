// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class RegexCallReplacementReaderTests
{
    private static readonly RegexMember Constructor = new(".ctor", ["string"], "void");

    private readonly GeneratedRegexMethodNamer _names = new();

    [Fact]
    public void EachCallGetsItsDeclarationsMethodUnlessTheGeneratorDeclined()
    {
        var calls = new Calls();
        calls.ByAssembly["app"] = [Call("app", 1, "a"), Call("app", 2, "declined"), Call("app", 3, "(")];
        calls.ByAssembly["package"] = [Call("package", 4, "a")];
        // The generator wrote new Regex("declined") where it writes code for the others.
        calls.ByAssembly["generated"] = [Call("generated", 9, "declined")];
        var target = new CallReplacementMethod("generated", Guid.NewGuid(), 0x06000007);
        var methods = new Methods { [_names.Name(Constructor, Declaration("a"))] = target };

        var replacements = Reader(calls, methods).Read(["app", "package"], "generated");

        Assert.Equal(
            [new CallReplacement(calls.ByAssembly["app"][0].Caller, 1, target), new CallReplacement(calls.ByAssembly["package"][0].Caller, 4, target)],
            replacements);
    }

    [Fact]
    public void ACallWithNoMethodForItIsAnError()
    {
        var calls = new Calls();
        calls.ByAssembly["app"] = [Call("app", 1, "a")];
        calls.ByAssembly["generated"] = [];

        Assert.Throws<KeyNotFoundException>(() => Reader(calls, new Methods()).Read(["app"], "generated"));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var validator = new RegexDeclarationValidator();

        Assert.Throws<ArgumentNullException>(() => new RegexCallReplacementReader(null!, validator, new Methods(), _names));
        Assert.Throws<ArgumentNullException>(() => new RegexCallReplacementReader(new Calls(), null!, new Methods(), _names));
        Assert.Throws<ArgumentNullException>(() => new RegexCallReplacementReader(new Calls(), validator, null!, _names));
        Assert.Throws<ArgumentNullException>(() => new RegexCallReplacementReader(new Calls(), validator, new Methods(), null!));
        Assert.Throws<ArgumentNullException>(() => Reader(new Calls(), new Methods()).Read(null!, "generated"));
    }

    private RegexCallReplacementReader Reader(Calls calls, Methods methods) => new(calls, new RegexDeclarationValidator(), methods, _names);

    private static RegexDeclaration Declaration(string pattern) => new RegexDeclaration(pattern, RegexOptions.None, HasTimeout: false);

    private static ConstantRegexCall Call(string assembly, int offset, string pattern) =>
        new(new(assembly, Guid.Empty, 0x06000001), offset, Constructor, Declaration(pattern));

    private sealed class Calls : IConstantRegexCallReader
    {
        public Dictionary<string, ImmutableArray<ConstantRegexCall>> ByAssembly { get; } = [];

        public ImmutableArray<ConstantRegexCall> Read(string assemblyPath) => ByAssembly[assemblyPath];
    }

    private sealed class Methods : Dictionary<string, CallReplacementMethod>, IGeneratedRegexMethodReader
    {
        public IReadOnlyDictionary<string, CallReplacementMethod> Read(string assemblyPath) => this;
    }
}
