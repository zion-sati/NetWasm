// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Path's lexical operations answer as desktop .NET's on Unix: combining, joining, splitting names and extensions,
// directory names, roots, full paths of rooted inputs (".." and "." collapsed), relative paths between rooted inputs,
// separator trimming and the invalid characters. Inputs are rooted, as the two runtimes' working directories differ.
public sealed class PathUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void PathAnswersAsDesktop() =>
        runner.Run(new("PathUpstream", "PathUpstream", Source, [0, 1, 2])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended),
            // GetFullPath reads the working directory, and GetRandomFileName WASI's random interface, as an
            // application's do.
            PlatformWorld = true,
        });

    private const string Source = """
        using System;
        using System.IO;

        namespace PathUpstream;

        public static class EntryPoint
        {
            private static int Hash(string? text)
            {
                if (text is null) return 7;
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }

            public static int Run(int input)
            {
                string[] names = ["/usr/lib/app.dll", "/a/b/../c/./d.tar.gz", "/root/", "/x/y.", "/", "/data/file", "/a//b///c"];
                var name = names[input % names.Length];
                var other = names[(input + 3) % names.Length];
                var hash = 0;
                hash = hash * 31 + Hash(Path.Combine(name, "child", "leaf.txt"));
                hash = hash * 31 + Hash(Path.Combine(name, "/abs"));
                hash = hash * 31 + Hash(Path.Join(name, "x", "/y"));
                hash = hash * 31 + Hash(Path.GetFileName(name));
                hash = hash * 31 + Hash(Path.GetFileNameWithoutExtension(name));
                hash = hash * 31 + Hash(Path.GetExtension(name));
                hash = hash * 31 + Hash(Path.ChangeExtension(name, ".bak"));
                hash = hash * 31 + Hash(Path.GetDirectoryName(name));
                hash = hash * 31 + Hash(Path.GetPathRoot(name));
                hash = hash * 31 + Hash(Path.GetFullPath(name));
                hash = hash * 31 + Hash(Path.GetFullPath("child/../leaf", name));
                hash = hash * 31 + Hash(Path.GetRelativePath(name, other));
                hash = hash * 31 + Hash(Path.TrimEndingDirectorySeparator(name));
                hash = hash * 31 + (Path.EndsInDirectorySeparator(name) ? 1 : 0) + (Path.HasExtension(name) ? 2 : 0) +
                    (Path.IsPathRooted(name) ? 4 : 0) + (Path.IsPathFullyQualified(name) ? 8 : 0);
                hash = hash * 31 + Path.GetInvalidPathChars().Length * 3 + Path.GetInvalidFileNameChars().Length;
                hash = hash * 31 + Path.DirectorySeparatorChar + Path.AltDirectorySeparatorChar + Path.PathSeparator +
                    Path.VolumeSeparatorChar;
                hash = hash * 31 + Path.GetRandomFileName().Length;
                try
                {
                    Path.GetFullPath("relative", "relative-base");
                }
                catch (ArgumentException exception)
                {
                    hash = hash * 31 + Hash(exception.Message);
                }
                return hash;
            }
        }
        """;
}
