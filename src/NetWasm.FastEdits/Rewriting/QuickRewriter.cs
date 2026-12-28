// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Puts changed method bodies and moved lines into the last output of the step. It does so only if the step would leave them
/// alone: no definition changed, it did not rewrite these methods, and none of them loads XAML now. Where no step changes anything,
/// the edit stays as the C# compiler writes it.
/// </summary>
internal sealed class QuickRewriter(IAssemblyOutliner outliner, IMethodReplacer replacer) : IQuickRewriter
{
    // Avalonia's step gives each caller of it another body.
    private const string XamlLoader = "Avalonia.Markup.Xaml.AvaloniaXamlLoader::Load`";

    private readonly IAssemblyOutliner _outliner = outliner ?? throw new ArgumentNullException(nameof(outliner));
    private readonly IMethodReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));

    public EmittedAssembly Rewrite(RewrittenAssembly last, EmittedAssembly source)
    {
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(source);
        var now = _outliner.Outline(source.Assembly, source.Symbols);
        if (!now.Definitions.AsSpan().SequenceEqual(last.Source.Definitions.AsSpan())) throw new BuildNeededException("A definition changed, not only the code in methods.");
        // The same definitions have the same methods.
        var changed = now.Methods.Where(method => method.Value.Body != last.Source.Methods[method.Key].Body).Select(static method => method.Key).ToFrozenSet();
        if (changed.FirstOrDefault(last.Rewritten.Contains) is { } rewritten) throw new BuildNeededException($"A later step of the build rewrites {rewritten}.");
        if (changed.FirstOrDefault(name => now.Methods[name].Body.Contains(XamlLoader, StringComparison.Ordinal)) is { } loads) throw new BuildNeededException($"{loads} loads XAML.");
        // What the C# compiler writes is the program then. Mono.Cecil would write it in another way.
        if (last.IsUnchanged) return source;
        // The step can take a method away, and then it has no lines either.
        var moved = now.Methods.Where(method => !changed.Contains(method.Key) && last.Tokens.ContainsKey(method.Key) && method.Value.Lines != last.Source.Methods[method.Key].Lines).Select(static method => method.Key).ToFrozenSet();
        return changed.Count + moved.Count == 0 ? last.Result : _replacer.Replace(last, source, now, changed, moved);
    }
}
