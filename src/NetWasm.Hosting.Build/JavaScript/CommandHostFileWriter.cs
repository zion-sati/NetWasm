// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class CommandHostFileWriter : ICommandHostFileWriter
{
    private readonly ICommandHostModuleWriter _modules;
    private readonly ICommandRunDeclarationWriter _declarations;

    public CommandHostFileWriter(ICommandHostModuleWriter modules, ICommandRunDeclarationWriter declarations)
    {
        _modules = modules ?? throw new ArgumentNullException(nameof(modules));
        _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    }

    public void Write(CommandHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Write(request.OutputPath, _modules.Write(File.ReadAllText(request.BundlePath), request.Files));
        Write(request.DeclarationPath, _declarations.Write(request.FileMounts));
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ReplaceLineEndings("\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
