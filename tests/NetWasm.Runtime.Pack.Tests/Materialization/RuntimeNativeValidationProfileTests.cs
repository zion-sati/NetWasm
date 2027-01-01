// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeNativeValidationProfileTests
{
    // A plain core module's runtime keeps only the runtime's own imports, so a WASI or Component
    // Model import is undeclared and the required environment import is no longer required.
    [Fact]
    public void WithoutWasiKeepsOnlyTheRuntimesOwnImports()
    {
        var profile = RuntimePackTestData.NativeProfile() with
        {
            Imports =
            [
                new("netwasm.application.v1", "netwasm.filter", [0x7f], [0x7f], true),
                new("env", "emscripten_notify_memory_growth", [0x7f], [], true),
                new("cm32p2|wasi:cli/environment@0.3", "get-environment", [0x7f], [], true),
                new("wasi:cli/stdout@0.3.2", "[stream-new-0]write-via-stream", [], [0x7e], false),
                new("$root", "[waitable-set-new]", [], [0x7f], false),
            ],
        };

        var stripped = profile.WithoutWasi();

        Assert.Equal(["netwasm.application.v1", "env"], stripped.Imports.Select(import => import.Module));
        Assert.Equal(profile.Features, stripped.Features);
        Assert.Equal(profile.Version, stripped.Version);
    }

    // Its random bits come from the host's function under the same width and signature, so randomized
    // hashing works beside native code. No other function of WASI's random interfaces is replaced.
    [Theory]
    [InlineData("cm32p2")]
    [InlineData("cm64p2")]
    public void WithoutWasiTakesRandomBitsFromTheHost(string width)
    {
        var profile = RuntimePackTestData.NativeProfile() with
        {
            Imports =
            [
                new(width + "|wasi:random/random@0.3", "get-random-u64", [], [0x7e], false),
                new(width + "|wasi:random/random@0.3", "get-random-bytes", [0x7e, 0x7f], [], false),
                new(width + "|wasi:random/insecure@0.3", "get-random-u64", [], [0x7e], false),
            ],
        };

        var import = Assert.Single(profile.WithoutWasi().Imports);

        Assert.Equal((width + "|netwasm:runtime/random@1", "get-random-u64", false), (import.Module, import.Name, import.Required));
        Assert.Empty(import.Parameters);
        Assert.Equal([0x7e], import.Results);
    }
}
