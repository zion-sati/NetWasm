// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.UpstreamTests;

namespace NetWasm.UpstreamTests.Tests;

/// <summary>The repository's upstream suites have generated tests that match their copied files.</summary>
public sealed class RepositorySuiteTests
{
    public static TheoryData<string> Suites()
    {
        var suites = new TheoryData<string>();
        foreach (string manifest in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "tests", "libraries"), UpstreamManifest.FileName, SearchOption.AllDirectories))
        {
            suites.Add(Path.GetRelativePath(RepositoryRoot(), Path.GetDirectoryName(manifest)!).Replace('\\', '/'));
        }

        return suites;
    }

    [Theory]
    [MemberData(nameof(Suites))]
    public void GeneratedTestsAreCurrent(string suite)
    {
        var error = new StringWriter();
        Assert.True(Program.Run(["check", Path.Combine(RepositoryRoot(), suite)], TextWriter.Null, error) == 0, error.ToString());
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NetWasm.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("NetWasm.slnx was not found above the test assembly.");
    }
}
