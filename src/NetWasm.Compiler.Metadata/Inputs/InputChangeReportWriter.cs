// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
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
            if (assembly.Change is AssemblyInputChange.BodiesChanged or AssemblyInputChange.Extended)
                text.Append(' ').Append(List(assembly.ChangedBodies));
            if (assembly.Change == AssemblyInputChange.Extended) text.Append(", added ").Append(List(assembly.Added));
            if (!assembly.Returned.IsEmpty) text.Append(", back ").Append(List(assembly.Returned));
            if (!assembly.Removed.IsEmpty) text.Append(", removed ").AppendJoin(", ", assembly.Removed);
            if (!assembly.Reannotated.IsEmpty) text.Append(", annotated anew ").Append(List(assembly.Reannotated));
            text.Append('\n');
        }
        text.Append(unchanged).Append(" unchanged, ").Append(changes.Removed).Append(" removed; ")
            .Append(changes.IsBodiesOnly ? "bodies only"
                : changes.Removed == 0 && changes.Assemblies.All(static assembly => assembly.Change is not
                    (AssemblyInputChange.ShapeChanged or AssemblyInputChange.Unknown or AssemblyInputChange.Joined)) ? "extended" : "shape changed").Append('\n');
        return text.ToString();
    }

    private static string List(ImmutableArray<int> tokens) =>
        $"{tokens.Length} ({string.Join(", ", tokens.Select(static token => "0x" + token.ToString("x8", CultureInfo.InvariantCulture)))})";
}
