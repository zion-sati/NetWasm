// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class CustomHostFileWriter : ICustomHostFileWriter
{
    private readonly IJavaScriptExportValidator _validator;
    private readonly ICustomHostModuleWriter _modules;
    private readonly ICustomHostDeclarationWriter _declarations;

    public CustomHostFileWriter(
        IJavaScriptExportValidator validator, ICustomHostModuleWriter modules, ICustomHostDeclarationWriter declarations)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _modules = modules ?? throw new ArgumentNullException(nameof(modules));
        _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    }

    public void Write(CustomHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _validator.Validate(request.Exports);
        var exports = request.Exports.OrderBy(export => export.Name, StringComparer.Ordinal).ToArray();
        Write(request.OutputPath, _modules.Write(File.ReadAllText(request.BundlePath), exports, request.Files));
        Write(request.DeclarationPath, _declarations.Write(exports, request.Files, request.FileMounts));
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ReplaceLineEndings("\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
