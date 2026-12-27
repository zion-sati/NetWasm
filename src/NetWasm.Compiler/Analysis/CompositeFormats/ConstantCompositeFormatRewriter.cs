// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

// string.Format(string, object...) and its overload with a provider read their format at run time and formats each argument through ISpanFormattable
// or IFormattable with whatever item format the hole names, so a program that reaches it carries the parser of
// every item format of every number type it boxes anywhere: most of a program that only encodes UTF-8, whose error
// messages are SR.Format calls. Where the format is a valid string constant that indexes only the arguments given,
// the call becomes TypedCompositeFormat.Format with the arguments as they were before boxing (the box goes) and a hole
// type for each, which writes the same text through CompositeFormatBuilder: a program then carries only its
// argument types' own formatting, as an interpolated string does, and the parser of item formats only for an argument
// a hole names one for, unless it is a primitive integer whose item formats are all hexadecimal, which HexHole writes
// without it. A reference whose static type nothing IFormattable can be is written by its ToString(), which
// is what string.Format writes for it with any item format; any other keeps string.Format's handling of an object.
// The format and the boxes are found where every path to the call agrees on them, so an argument written with ?. or
// ?? after them does not hide them; a box goes only where the call alone reads what it pushed. The call is passed the
// format encoded as CompositeFormatParser writes it, which CoreLib reads without parsing, so a format the call does not
// alone read, or with an alignment past the encoding's, keeps string.Format. Where no provider is passed (so no custom
// formatter), no hole has an alignment or item format, and every argument is a string, a class written by its
// ToString() (named by one hole at most unless a string, as each hole reads ToString() again) or a boxed primitive
// integer, the call becomes StringCompositeFormat.Format, each integer's box a call to StringCompositeFormat.Text: the
// text is the same without CompositeFormatBuilder, so an error message naming a parameter, a type or an index costs the
// program no formatting code beyond the integer's ToString(). The integer is written where it was boxed, before the
// arguments after it are evaluated: only an argument that changes the current culture between the two could tell. Two
// forward analyses of the body, each linear in it for the few values a stack holds, serve every call in it. Under
// System.Resources.UseSystemResourceKeys, CoreLib's SR.Format writes the key and each argument's ToString() joined by
// ", " (a call of keys): it is written as the format of the key, escaped, then ", {0}", ", {1}" and so on would be, on
// the string path whatever its arguments, as Join writes each by its ToString() and nothing for null: an integer's box
// becomes Text, any other box stays for its ToString(), and a reference is written by its ToString(). Its params
// overload writes the key, ", " and the array's elements joined by ", ", the same text for an array the call builds.
// Join reads its arguments back from an inline array or an array of objects, which leaves no ToString() call a receiver
// type the program can name, so every override a program instantiates would be reached by dispatch; the string path
// calls each argument's own. StringBuilder.AppendFormat with a constant format (AggregateException.ToString's inner
// exception headers) becomes TypedCompositeFormat.AppendFormat the same way, never StringCompositeFormat: its builder
// writes to the StringBuilder in AppendFormat's order, so what the builder holds when a hole throws or MaxCapacity is
// reached is AppendFormat's.
internal sealed class ConstantCompositeFormatRewriter(
    ICompositeFormatCallResolver formatCalls,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IStaticReferenceTypeAnalyzer staticTypes,
    ICompositeFormatArgumentLocator locator,
    ICompositeFormatReceiverVerifier receivers,
    ICompositeFormatStringReader formats,
    ICompositeFormatArgumentTyper typer,
    ICompositeFormatTextSelector texts,
    ICompositeFormatCallWriter writer) : IMethodRewriteRule
{
    private readonly ICompositeFormatCallResolver _formatCalls =
        formatCalls ?? throw new ArgumentNullException(nameof(formatCalls));
    private readonly IControlFlowGraphBuilder _graphs =
        graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks =
        stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins =
        origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IStaticReferenceTypeAnalyzer _staticTypes =
        staticTypes ?? throw new ArgumentNullException(nameof(staticTypes));
    private readonly ICompositeFormatArgumentLocator _locator =
        locator ?? throw new ArgumentNullException(nameof(locator));
    private readonly ICompositeFormatReceiverVerifier _receivers =
        receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly ICompositeFormatStringReader _formats =
        formats ?? throw new ArgumentNullException(nameof(formats));
    private readonly ICompositeFormatArgumentTyper _typer =
        typer ?? throw new ArgumentNullException(nameof(typer));
    private readonly ICompositeFormatTextSelector _texts =
        texts ?? throw new ArgumentNullException(nameof(texts));
    private readonly ICompositeFormatCallWriter _writer =
        writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(instruction => _formatCalls.Resolve(instruction) is not null))
        {
            return body;
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        var scan = new CompositeFormatScan(body, validated, _origins.Analyze(validated));
        var declared = new Lazy<IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>>(
            () => _staticTypes.Analyze(validated));
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        // Each element of a params array no longer stored leaves a value more on the stack for the call.
        var maximumStack = body.MaxStack;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (_formatCalls.Resolve(body.Instructions[index]) is not { } call ||
                _locator.Locate(scan, index, call) is not { } sources)
            {
                continue;
            }
            if (call.Params)
            {
                maximumStack = Math.Max(maximumStack, body.MaxStack + sources.Arguments.Length);
            }
            if (!_receivers.Verify(scan, index, call, sources.FormatSlot) ||
                _formats.Read(scan, index, call, sources) is not { } format)
            {
                continue;
            }
            var arguments = _typer.Type(scan, sources, format, declared);
            rewritten ??= body.Instructions.ToBuilder();
            _writer.Write(rewritten, index, call, sources, format, arguments, _texts.Select(call, format, arguments));
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable(), MaxStack = maximumStack };
    }
}
