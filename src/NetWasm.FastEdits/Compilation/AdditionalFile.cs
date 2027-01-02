// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NetWasm.FastEdits.Compilation;

/// <summary>An additional file as it was when the project was loaded.</summary>
internal sealed class AdditionalFile(string path, SourceText text) : AdditionalText
{
    private readonly SourceText _text = text ?? throw new ArgumentNullException(nameof(text));

    public override string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));

    public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
}
