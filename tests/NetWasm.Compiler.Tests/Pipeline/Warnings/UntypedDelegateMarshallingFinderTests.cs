// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class UntypedDelegateMarshallingFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly MethodInstanceModel ToPointer = Method(1, CoreLib, "Marshal", "GetFunctionPointerForDelegate");
    private static readonly MethodInstanceModel ToDelegate = Method(2, CoreLib, "Marshal", "GetDelegateForFunctionPointer");
    private static readonly MethodInstanceModel Typed = Method(3, CoreLib, "Marshal", "GetFunctionPointerForDelegate", arity: 1);
    private static readonly MethodInstanceModel First = Method(4, ValidationTestData.Assembly, "Program", "First");
    private static readonly MethodInstanceModel Second = Method(5, ValidationTestData.Assembly, "Program", "Second");

    // Once for each caller and overload, in the callers' order.
    [Fact]
    public void WarnsForEachCallerOfAnOverloadWithoutTheType()
    {
        var warnings = Find((ToPointer, []), (ToDelegate, []), (Typed, []), (Second, [ToPointer]), (First, [ToPointer, Typed, ToDelegate, ToPointer]));

        Assert.Collection(warnings.Select(static warning => warning.Text),
            static message => Assert.StartsWith("First, or a method inlined into it, calls Marshal.GetDelegateForFunctionPointer without", message),
            static message => Assert.StartsWith("First, or a method inlined into it, calls Marshal.GetFunctionPointerForDelegate without", message),
            static message => Assert.StartsWith("Second, or a method inlined into it, calls Marshal.GetFunctionPointerForDelegate without", message));
    }

    // The typed overload, and methods of these names elsewhere.
    [Fact]
    public void OtherCallsAreNotReported()
    {
        var own = Method(6, ValidationTestData.Assembly, "Marshal", "GetFunctionPointerForDelegate");
        var other = Method(7, CoreLib, "Marshal", "SizeOf");

        var warnings = Find((Typed, []), (own, []), (other, []), (First, [Typed, own, other]));

        Assert.Empty(warnings.Select(static warning => warning.Text));
    }

    private static ImmutableArray<ProgramWarning> Find(params (MethodInstanceModel Method, MethodInstanceModel[] Calls)[] methods) =>
        ProgramWarningFinders.Find(new UntypedDelegateMarshallingFinder(), ReportedPrograms.Of(methods), new Names());

    private static MethodInstanceModel Method(int token, AssemblyIdentity assembly, string type, string name, int arity = 0)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        return new(new MethodDefinitionModel(new(assembly, 0x06000000 + token), new(assembly, 0x02000001), name, true, signature, 1) { GenericArity = arity },
            CliTypeIdentity.Named(assembly, "System.Runtime.InteropServices", type, isValueType: false), [], signature);
    }

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
