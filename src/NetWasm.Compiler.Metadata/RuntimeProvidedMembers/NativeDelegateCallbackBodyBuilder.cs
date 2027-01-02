// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// The body of a delegate type's native callback, whose last parameter is the pointer native code called:
//   convert the arguments; result = ((TDelegate)DelegateOf(pointer)).Invoke(arguments); convert the result and what is by reference
// Nothing is freed on the way out of an exception: one that leaves the callback ends the program.
internal sealed class NativeDelegateCallbackBodyBuilder : INativeDelegateCallbackBodyBuilder
{
    private readonly IMethodRepository _methods;
    private readonly INativeDelegatePointerMemberFinder _table;
    private readonly INativeCallbackClassifier _classifier;
    private readonly ICilBodyLayout _layout;

    public NativeDelegateCallbackBodyBuilder(IMethodRepository methods, INativeDelegatePointerMemberFinder table,
        INativeCallbackClassifier classifier, ICilBodyLayout layout)
    {
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public CilMethodBody Build(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var invoke = _methods.GetMethod(method.Definition.NativeDelegateCallbackOf ?? throw new ArgumentException(
            "The method is no delegate type's native callback.", nameof(method)));
        // The stub that calls a native function as this delegate type carries the declaration and native signature of both.
        var native = _methods.GetMethod(invoke.NativeDelegateStub!.Value).NativeMarshallingStub!.FunctionPointer!;
        var streams = _classifier.Classify(method, invoke.Signature, native);
        CilBodyElement[] elements =
        [
            .. streams.Arguments.SelectMany(static argument => argument.Marshal),
            .. streams.Result.Prepare,
            Argument(method.Signature.ParameterSignatureTypes.Length - 1),
            Call(_table.Find("DelegateOf")),
            Op(CilOperation.CastClass, new CilOperand.TypeIdentity(method.DeclaringType)),
            .. streams.Arguments.SelectMany(static argument => argument.Load),
            Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(new(invoke, method.DeclaringType, [], invoke.Signature))),
            .. streams.Result.Store,
            .. streams.Arguments.SelectMany(static argument => argument.Unmarshal),
            .. streams.Result.Load,
            Op(CilOperation.Return),
        ];
        return _layout.Lay(
            new([.. streams.Arguments.SelectMany(static argument => argument.Locals), .. streams.Result.Locals], [.. elements], []),
            method,
            maxStack: invoke.Signature.ParameterSignatureTypes.Length + 4);
    }
}
