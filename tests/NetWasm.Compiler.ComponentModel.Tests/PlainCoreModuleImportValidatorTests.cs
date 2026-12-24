// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class PlainCoreModuleImportValidatorTests
{
    [Theory]
    [InlineData("cm32p2|example:host/log")]
    [InlineData("cm64p2|example:host/log")]
    [InlineData("cm32p2|")]
    [InlineData("cm32p2|netwasm:http-client/client@1")]
    public void AcceptsTheWorldsOwnFunctions(string module)
    {
        using var files = new ComponentModelTestFiles();
        var path = files.PathFor("plugin.wasm");
        File.WriteAllBytes(path, Module((module, "write")));

        PlainCoreModuleImports.Validator().Validate(path);
        PlainCoreModuleImports.Validator().Validate(Write(files, "empty.wasm", Module()));
    }

    // The host's random bits for the hash seed, on either target, beside the world's functions.
    [Theory]
    [InlineData("cm32p2|netwasm:runtime/random@1")]
    [InlineData("cm64p2|netwasm:runtime/random@1")]
    public void AcceptsTheHostsRandomBits(string module)
    {
        using var files = new ComponentModelTestFiles();
        var path = Write(files, "plugin.wasm", Module(("cm32p2|example:host/log", "write"), (module, "get-random-u64")));

        PlainCoreModuleImports.Validator().Validate(path);
    }

    // netwasm:runtime is reserved: no other function of it, nor its random bits under another name.
    [Theory]
    [InlineData("cm32p2|netwasm:runtime/random@1", "get-random-u32")]
    [InlineData("cm32p2|netwasm:runtime/random@2", "get-random-u64")]
    [InlineData("cm32p2|netwasm:runtime/clock@1", "now")]
    [InlineData("netwasm:runtime/random@1", "get-random-u64")]
    [InlineData("cm33p2|netwasm:runtime/random@1", "get-random-u64")]
    public void RejectsTheRestOfTheRuntimesInterfaces(string module, string name)
    {
        using var files = new ComponentModelTestFiles();
        var path = Write(files, "plugin.wasm", Module((module, name)));

        var exception = Assert.Throws<Core.CompilerException>(() => PlainCoreModuleImports.Validator().Validate(path));

        Assert.Contains($"it imports '{module}#{name}'", exception.Message);
    }

    [Theory]
    [InlineData("cm32p2|wasi:cli/stdout@0.3")]
    [InlineData("$root")]
    [InlineData("netwasm.application.v1")]
    [InlineData("cm33p2|example:host/log")]
    [InlineData("|example:host/log")]
    public void RejectsWasiBuiltInsAndAnythingElse(string module)
    {
        using var files = new ComponentModelTestFiles();
        var path = Write(files, "plugin.wasm", Module(("cm32p2|example:host/log", "write"), (module, "f")));

        var exception = Assert.Throws<Core.CompilerException>(() => PlainCoreModuleImports.Validator().Validate(path));

        Assert.Contains($"it imports '{module}#f'", exception.Message);
    }

    [Fact]
    public void RejectsImportsItCannotRead()
    {
        using var files = new ComponentModelTestFiles();
        // A memory import is not a function.
        var path = Write(files, "memory.wasm",
        [
            0, (byte)'a', (byte)'s', (byte)'m', 1, 0, 0, 0,
            2, 11, 1, 3, (byte)'e', (byte)'n', (byte)'v', 3, (byte)'m', (byte)'e', (byte)'m', 2, 0,
        ]);

        Assert.Throws<Core.CompilerException>(() => PlainCoreModuleImports.Validator().Validate(path));
        Assert.Throws<ArgumentException>(() => PlainCoreModuleImports.Validator().Validate(" "));

        // A type section with a GC struct type: the reader does not model it, so the module's
        // imports are not known to be scalar functions.
        var structType = Write(files, "struct.wasm",
        [
            0, (byte)'a', (byte)'s', (byte)'m', 1, 0, 0, 0,
            1, 3, 1, 0x5f, 0,
        ]);
        var exception = Assert.Throws<Core.CompilerException>(
            () => PlainCoreModuleImports.Validator().Validate(structType));
        Assert.Contains("imports must be functions of scalar core types", exception.Message);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PlainCoreModuleImportValidator(null!, new NetWasm.Compiler.ComponentModel.Raw.WasmFunctionImportReader()));
        Assert.Throws<ArgumentNullException>(() =>
            new PlainCoreModuleImportValidator(new SystemByteFileReader(), null!));
    }

    private static string Write(ComponentModelTestFiles files, string name, byte[] bytes)
    {
        var path = files.PathFor(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    // A module of one () -> () type and a function import of it per (module, name).
    private static byte[] Module(params (string Module, string Name)[] imports)
    {
        var bytes = new List<byte> { 0, (byte)'a', (byte)'s', (byte)'m', 1, 0, 0, 0, 1, 4, 1, 0x60, 0, 0 };
        if (imports.Length == 0)
        {
            return [.. bytes];
        }
        var section = new List<byte> { (byte)imports.Length };
        foreach (var (module, name) in imports)
        {
            foreach (var text in new[] { module, name })
            {
                var encoded = Encoding.UTF8.GetBytes(text);
                section.Add((byte)encoded.Length);
                section.AddRange(encoded);
            }
            section.Add(0);
            section.Add(0);
        }
        bytes.Add(2);
        bytes.Add((byte)section.Count);
        bytes.AddRange(section);
        return [.. bytes];
    }
}
