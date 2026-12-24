// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal sealed class WasmToolsCacheEntryWriter : IWasmToolsCacheEntryWriter
{
    public bool Write(string path, ToolResult result, string? outputPath)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var output = outputPath is null ? null : File.ReadAllBytes(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var writer = new BinaryWriter(File.Create(temporary), Encoding.UTF8))
            {
                writer.Write(WasmToolsCacheEntryFormat.Magic);
                writer.Write(result.ExitCode);
                writer.Write(result.StandardOutput);
                writer.Write(result.StandardError);
                writer.Write(output is not null);
                if (output is not null)
                {
                    writer.Write(output.Length);
                    writer.Write(output);
                }
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception exception) when (WasmToolsCacheFailures.IsFileSystemFailure(exception))
        {
            // The cache only saves time.
            return false;
        }
        finally
        {
            try { File.Delete(temporary); } catch (IOException) { }
        }
    }
}
