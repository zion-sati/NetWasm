// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Toolchain.Tests;

public sealed class JcoPatchArtifactTests
{
    public static TheoryData<string, string> HomePathsInPatchedFiles()
    {
        var data = new TheoryData<string, string>();
        foreach (var file in new[]
                 {
                     "js-component-bindgen-component.core.wasm",
                     "js-component-bindgen-component.core2.wasm",
                     "js-component-bindgen-component.core3.wasm",
                     "js-component-bindgen-component.core4.wasm",
                     "js-component-bindgen-component-instantiation.js",
                     "preview3-shim-stream.js",
                     "preview3-shim-http-client.js",
                     "preview3-shim-tcp.js",
                     "preview3-shim-udp.js",
                     "preview3-shim-http-worker.bundle.js",
                     "preview3-shim-tcp-worker.bundle.js",
                     "preview3-shim-udp-worker.bundle.js",
                 })
        {
            foreach (var prefix in new[] { "/" + "Users/", "/" + "home/", @"C:\" + "Users\\" })
            {
                data.Add(file, prefix);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(HomePathsInPatchedFiles))]
    public void PatchedFilesContainNoBuildMachineHomePath(string file, string prefix)
    {
        var repository = FindRepositoryRoot();
        var contents = File.ReadAllBytes(Path.Combine(repository, "eng", "jco-patches",
            "1.44.0-netwasm.3", file));

        Assert.Equal(-1, contents.AsSpan().IndexOf(Encoding.UTF8.GetBytes(prefix)));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
            && !File.Exists(Path.Combine(directory.FullName, "NetWasm.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException(
            "The NetWasm repository root was not found.");
    }
}
