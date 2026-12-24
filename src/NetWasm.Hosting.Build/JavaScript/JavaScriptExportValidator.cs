// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class JavaScriptExportValidator(
    IReadOnlySet<string> reservedNames,
    IUnsupportedJavaScriptExportDescriber unsupported) : IJavaScriptExportValidator
{
    private readonly IReadOnlySet<string> _reservedNames =
        reservedNames ?? throw new ArgumentNullException(nameof(reservedNames));
    private readonly IUnsupportedJavaScriptExportDescriber _unsupported =
        unsupported ?? throw new ArgumentNullException(nameof(unsupported));

    public void Validate(IEnumerable<WorkerJavaScriptExport> exports)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var export in exports)
        {
            ArgumentNullException.ThrowIfNull(export);
            if (string.IsNullOrWhiteSpace(export.Name) || _reservedNames.Contains(export.Name)
                || !names.Add(export.Name) || export.Parameters.IsDefault
                || export.AsyncReturn is not null and not "task" and not "value-task")
            {
                throw new InvalidTaskInputException($"JavaScript export '{export.Name}' is invalid for this host.");
            }
            foreach (var parameter in export.Parameters) JavaScriptExportTypes.TypeScriptType(parameter, allowVoid: false);
            JavaScriptExportTypes.TypeScriptType(export.Result, allowVoid: true);
            if (_unsupported.Describe(export) is { } reason) throw new JavaScriptExportRealmException(reason);
        }
    }
}
