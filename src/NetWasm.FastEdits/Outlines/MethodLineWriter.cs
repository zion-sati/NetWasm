// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Text;

namespace NetWasm.FastEdits.Outlines;

/// <summary>Writes where the instructions of a method are in the sources.</summary>
internal sealed class MethodLineWriter(MetadataReader symbols)
{
    private readonly Dictionary<DocumentHandle, string> _documents = [];

    public string Write(MethodDefinitionHandle method)
    {
        // The C# compiler and Mono.Cecil write a row for each method.
        var lines = symbols.GetMethodDebugInformation(method.ToDebugInformationHandle());
        if (lines.SequencePointsBlob.IsNil) return "";
        var text = new StringBuilder();
        foreach (var point in lines.GetSequencePoints())
            text.Append(point.Offset).Append(' ').Append(Name(point.Document)).Append(' ').Append(point.StartLine).Append(',').Append(point.StartColumn)
                .Append('-').Append(point.EndLine).Append(',').Append(point.EndColumn).Append('\n');
        return text.ToString();
    }

    private string Name(DocumentHandle document)
    {
        if (!_documents.TryGetValue(document, out var name)) _documents[document] = name = symbols.GetString(symbols.GetDocument(document).Name);
        return name;
    }
}
