// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal sealed class UnsafeAccessorFailureBuilder(ITypeFinder types, IMethodRepository methods)
    : IUnsafeAccessorFailureBuilder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    // The CLR's failure for an attribute it cannot read is the COMException its HRESULT maps to, with the message the
    // runtime gives that HRESULT.
    private const int InvalidAttributeBlob = unchecked((int)0x801311C2);
    private const string InvalidAttributeBlobMessage = "Known custom attribute blob has bad format. (0x801311C2)";

    public UnsafeAccessorBinding.Failure Build(UnsafeAccessorFailure failure)
    {
        var exception = _types.FindType(failure switch
        {
            UnsafeAccessorFailure.AmbiguousMatch => "System.Reflection.AmbiguousMatchException",
            UnsafeAccessorFailure.FileNotFound => "System.IO.FileNotFoundException",
            UnsafeAccessorFailure.AttributeBlobFormat => "System.Runtime.InteropServices.COMException",
            _ => $"System.{failure}Exception",
        }, "an [UnsafeAccessor] method whose target does not exist");
        ImmutableArray<CilOperand> arguments = failure == UnsafeAccessorFailure.AttributeBlobFormat
            ? [new CilOperand.UserString(InvalidAttributeBlobMessage), new CilOperand.ConstantI4(InvalidAttributeBlob)]
            : [];
        var constructor = exception.Methods.Select(_methods.GetMethod)
            .ContractMember(method => method.Name == ".ctor" && !method.IsStatic &&
                    method.Signature.ParameterTypes.SequenceEqual(arguments.Select(argument =>
                        argument is CilOperand.UserString ? CliValueKind.ManagedReference : CliValueKind.I4)),
                exception.FullName, ".ctor", arguments.IsEmpty ? "of no parameters" : "of a string and an int32");
        return new(new(constructor, CliTypeIdentity.FromDefinition(exception), [], constructor.Signature))
        {
            Arguments = arguments,
        };
    }
}
