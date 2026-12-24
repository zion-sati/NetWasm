// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.IO;

namespace NetWasm.Toolchain.Resolution;

internal sealed class JavaScriptClosureFileLister : IJavaScriptClosureFileLister
{
    public IEnumerable<string> List(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            foreach (var directory in Directory.EnumerateDirectories(current))
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException(
                        $"The JavaScript closure contains a symbolic or reparse directory '{directory}'.");
                }

                pending.Push(directory);
            }

            foreach (var file in Directory.EnumerateFiles(current))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException(
                        $"The JavaScript closure contains a symbolic or reparse file '{file}'.");
                }

                yield return file;
            }
        }
    }
}
