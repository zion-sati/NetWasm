// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class MemberMethodSupportChecker(
    IRuntimeIntrinsicRegistry intrinsics,
    IDelegateTypeRecognizer delegateTypes,
    ISupportedParameterChecker parameters,
    IConstructibleTypeChecker constructibles,
    ISupportedReceiverChecker receivers,
    ISupportedResultChecker results) : IMemberMethodSupportChecker
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly ISupportedParameterChecker _parameters = parameters ??
        throw new ArgumentNullException(nameof(parameters));
    private readonly IConstructibleTypeChecker _constructibles = constructibles ??
        throw new ArgumentNullException(nameof(constructibles));
    private readonly ISupportedReceiverChecker _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly ISupportedResultChecker _results = results ?? throw new ArgumentNullException(nameof(results));

    public bool Check(MethodInstanceModel method)
    {
        var definition = method.Definition;
        if (definition.Name == ".cctor" ||
            _intrinsics.TryGetIntrinsic(definition.Key, out _) ||
            _delegateTypes.Recognize(method.DeclaringType) ||
            !method.Signature.ParameterSignatureTypes.All(_parameters.Check))
        {
            return false;
        }
        // ".ctor" names only instance constructors; the type initializer is ".cctor".
        if (definition.Name == ".ctor")
        {
            return _constructibles.Check(method.DeclaringType);
        }
        return (!definition.IsAbstract || definition.IsVirtual) &&
            (definition.IsStatic || _receivers.Check(method.DeclaringType)) &&
            (method.Signature.ReturnSignatureType.StackKind == CliValueKind.Void ||
                _results.Check(method.Signature.ReturnSignatureType));
    }
}
