// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Compilation;

internal static class AnalyzerConfigCheck
{
    // An edit would not show what each build does. The C# compiler says some of it of each file.
    public static void Check(AnalyzerConfigSet configuration, string path)
    {
        if (configuration.GetOptionsForSourcePath(path).Diagnostics.FirstOrDefault() is { } warning) throw Refuse(warning);
    }

    public static BuildNeededException Refuse(Diagnostic warning) => new($"The C# compiler warns about the configuration: {warning.GetMessage(CultureInfo.InvariantCulture)}");
}
