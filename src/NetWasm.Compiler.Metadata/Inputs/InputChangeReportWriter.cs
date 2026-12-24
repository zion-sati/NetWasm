// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NetWasm.Compiler.Metadata.Inputs;

public sealed class InputChangeReportWriter : IInputChangeReportWriter
{
    public string Write(CompilationInputChanges changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var text = new StringBuilder();
        var unchanged = 0;
        foreach (var assembly in changes.Assemblies)
        {
            if (assembly.Change == AssemblyInputChange.Unchanged)
            {
                unchanged++;
                continue;
            }
            text.Append(assembly.Name).Append(": ").Append(assembly.Change);
            if (assembly.Change == AssemblyInputChange.BodiesChanged)
            {
                text.Append(' ').Append(assembly.ChangedBodies.Length).Append(" (")
                    .AppendJoin(", ", assembly.ChangedBodies.Select(token => "0x" + token.ToString("x8", CultureInfo.InvariantCulture)))
                    .Append(')');
            }
            text.Append('\n');
        }
        text.Append(unchanged).Append(" unchanged, ").Append(changes.Removed).Append(" removed; ")
            .Append(changes.IsBodiesOnly ? "bodies only" : "shape changed").Append('\n');
        return text.ToString();
    }
}
