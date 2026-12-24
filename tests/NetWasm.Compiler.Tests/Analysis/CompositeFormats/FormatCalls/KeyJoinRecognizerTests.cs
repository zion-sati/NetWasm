// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.FormatCalls;

public sealed class KeyJoinRecognizerTests
{
    private static readonly CompositeFormatCall Array = new(0, Provider: false, Params: true);

    [Fact]
    public void RecognizesTheKeyJoinedToItsObjects()
    {
        for (var arguments = 1; arguments <= 3; arguments++)
        {
            Assert.True(Recognizes(Join(arguments + 1), new(arguments, Provider: false)));
        }
        Assert.False(Recognizes(Join(2), new(2, Provider: false)));
        Assert.False(Recognizes(Join(2), new(1, Provider: true)));
    }

    [Fact]
    public void RecognizesTheKeyJoinedToAnArray()
    {
        Assert.True(Recognizes(ArrayJoin(), Array));
        Assert.False(Recognizes(ArrayJoin(), Array with { Provider = true }));
        Assert.False(Recognizes(ArrayJoin(), new(1, Provider: false)));
    }

    // The branch the switches left out may follow the return.
    [Fact]
    public void OnlyWhatRunsCounts()
    {
        Assert.True(Recognizes([.. Join(2), (CilOperation.LoadNull, null), FormatMethods.Return], new(1, Provider: false)));
        Assert.False(Recognizes([.. Join(2).SkipLast(1)], new(1, Provider: false)));
        foreach (var index in Enumerable.Range(0, Join(2).Length))
        {
            var changed = Join(2);
            changed[index] = (CilOperation.LoadNull, null);
            Assert.False(Recognizes(changed, new(1, Provider: false)), $"instruction {index}");
        }
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => new KeyJoinRecognizer().Recognizes(null!, Array));

    private static bool Recognizes((CilOperation, CilOperand?)[] code, CompositeFormatCall shape) =>
        new KeyJoinRecognizer().Recognizes(FormatMethods.Body(code), shape);

    // return string.Join(", ", p0, p1...);
    private static (CilOperation Operation, CilOperand? Operand)[] Join(int parameters)
    {
        var helpers = CliTypeIdentity.Named(FormatMethods.Assembly, "", "<PrivateImplementationDetails>", isValueType: false);
        var span = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new("NetWasm.CoreLib"), "System", "ReadOnlySpan`1", isValueType: true), [FormatMethods.Object]);
        var code = new List<(CilOperation, CilOperand?)>
        {
            (CilOperation.LoadString, new CilOperand.UserString(", ")),
            (CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            (CilOperation.InitializeObject, new CilOperand.TypeIdentity(helpers)),
        };
        for (var parameter = 0; parameter < parameters; parameter++)
        {
            code.AddRange(
            [
                (CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(parameter)),
                FormatMethods.Call(FormatMethods.Method("InlineArrayElementRef", helpers)),
                FormatMethods.Load(parameter),
                (CilOperation.StoreObject, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference))),
            ]);
        }
        code.AddRange(
        [
            (CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(parameters)),
            FormatMethods.Call(FormatMethods.Method("InlineArrayAsReadOnlySpan", helpers)),
            FormatMethods.Call(FormatMethods.Method("Join", FormatMethods.Text, FormatMethods.Text, span)),
            FormatMethods.Return,
        ]);
        return [.. code];
    }

    // return args is null ? format : format + ", " + string.Join(", ", args);
    private static (CilOperation Operation, CilOperand? Operand)[] ArrayJoin()
    {
        var text = FormatMethods.Text;
        return
        [
            FormatMethods.Load(1),
            (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(9)),
            FormatMethods.Load(0),
            (CilOperation.LoadString, new CilOperand.UserString(", ")),
            (CilOperation.LoadString, new CilOperand.UserString(", ")),
            FormatMethods.Load(1),
            FormatMethods.Call(FormatMethods.Method("Join", text, text, FormatMethods.Objects)),
            FormatMethods.Call(FormatMethods.Method("Concat", text, text, text, text)),
            FormatMethods.Return,
            FormatMethods.Load(0),
            FormatMethods.Return,
        ];
    }
}
