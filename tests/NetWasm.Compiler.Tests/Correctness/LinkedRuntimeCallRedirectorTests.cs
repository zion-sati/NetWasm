// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Runtime.Pack.Materialization;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class LinkedRuntimeCallRedirectorTests : IDisposable
{
    private readonly string _module = Path.GetTempFileName();

    public void Dispose() => File.Delete(_module);

    [Fact]
    public void RedirectsTheCallsOfARuntimeWithAskingTrampolines()
    {
        File.WriteAllBytes(_module, [1, 2, 3]);
        var calls = new RecordingCalls();

        new LinkedRuntimeCallRedirector(new Layouts(["netwasm_calli_1"]), calls).Redirect(_module, "layout.json");

        Assert.Equal([1, 2, 3], calls.Module);
        Assert.Equal(["netwasm_calli_1"], calls.Trampolines);
        Assert.Equal([4, 5], File.ReadAllBytes(_module));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LeavesARuntimeWithoutThem(bool hasCallbacks)
    {
        File.WriteAllBytes(_module, [1, 2, 3]);
        var calls = new RecordingCalls();

        new LinkedRuntimeCallRedirector(new Layouts(hasCallbacks ? [] : null), calls).Redirect(_module, "layout.json");

        Assert.Null(calls.Module);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(_module));
    }

    [Fact]
    public void RequiresItsDependenciesAndTheModulePath()
    {
        Assert.Throws<ArgumentNullException>(() => new LinkedRuntimeCallRedirector(null!, new RecordingCalls()));
        Assert.Throws<ArgumentNullException>(() => new LinkedRuntimeCallRedirector(new Layouts(null), null!));
        Assert.Throws<ArgumentException>(() =>
            new LinkedRuntimeCallRedirector(new Layouts(null), new RecordingCalls()).Redirect(" ", "layout.json"));
    }

    private sealed class Layouts(string[]? asking) : IRuntimeLayoutReader
    {
        public RuntimeLayout Read(string path)
        {
            Assert.Equal("layout.json", path);
            return new(asking is null ? 3 : 4, "wasm32", 0)
            {
                NativeCallbackSupport = asking is null ? null : new("callbacks.o", "", [], [], [], [.. asking], [.. asking]),
            };
        }
    }

    private sealed class RecordingCalls : IRuntimeIndirectCallRedirector
    {
        public byte[]? Module { get; private set; }
        public ImmutableArray<string> Trampolines { get; private set; }

        public byte[] Redirect(ReadOnlyMemory<byte> module, ImmutableArray<string> trampolines)
        {
            Module = module.ToArray();
            Trampolines = trampolines;
            return [4, 5];
        }
    }
}
