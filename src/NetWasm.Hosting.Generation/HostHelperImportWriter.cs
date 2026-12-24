// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;

namespace NetWasm.Hosting.Generation;

/// <summary>Imports helpers from the folder of the hosting sources or their own URL, in a fixed order.</summary>
public sealed class HostHelperImportWriter : IHostHelperImportWriter
{
    private readonly string _folder;

    /// <param name="folder">The specifier of the hosting sources' folder, without a slash at its end.</param>
    public HostHelperImportWriter(string folder) => _folder = folder ?? throw new ArgumentNullException(nameof(folder));

    public string Write(IEnumerable<HostHelper> helpers)
    {
        ArgumentNullException.ThrowIfNull(helpers);
        var code = new StringBuilder();
        foreach (var module in helpers.Distinct().GroupBy(helper => helper.Module).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var names = string.Join(", ", module.Select(helper => helper.Alias is null ? helper.Name : $"{helper.Name} as {helper.Alias}").Order(StringComparer.Ordinal));
            var specifier = module.Key.Contains("://", StringComparison.Ordinal) ? module.Key : $"{_folder}/{module.Key}";
            code.Append(CultureInfo.InvariantCulture, $"import {{ {names} }} from \"{specifier}\";\n");
        }
        return code.ToString();
    }
}
