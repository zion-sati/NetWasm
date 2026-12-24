// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline.Reporters;

public sealed class UntypedDelegateMarshallingReporterTests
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
        var logger = new CompilerTestLogger<UntypedDelegateMarshallingReporter>();

        Report(logger, (ToPointer, []), (ToDelegate, []), (Typed, []), (Second, [ToPointer]), (First, [ToPointer, Typed, ToDelegate, ToPointer]));

        Assert.Equal(LogLevel.Warning, logger.Level);
        Assert.Collection(logger.Messages,
            static message => Assert.StartsWith("First, or a method inlined into it, calls Marshal.GetDelegateForFunctionPointer without", message),
            static message => Assert.StartsWith("First, or a method inlined into it, calls Marshal.GetFunctionPointerForDelegate without", message),
            static message => Assert.StartsWith("Second, or a method inlined into it, calls Marshal.GetFunctionPointerForDelegate without", message));
    }

    // The typed overload, and methods of these names elsewhere.
    [Fact]
    public void OtherCallsAreNotReported()
    {
        var logger = new CompilerTestLogger<UntypedDelegateMarshallingReporter>();
        var own = Method(6, ValidationTestData.Assembly, "Marshal", "GetFunctionPointerForDelegate");
        var other = Method(7, CoreLib, "Marshal", "SizeOf");

        Report(logger, (Typed, []), (own, []), (other, []), (First, [Typed, own, other]));

        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void ReportsNothingWithoutAWarningLogger() =>
        Report(NullLogger<UntypedDelegateMarshallingReporter>.Instance, (ToPointer, []), (First, [ToPointer]));

    [Fact]
    public void NeedsAProgramAndItsSymbols()
    {
        var reporter = new UntypedDelegateMarshallingReporter(new CompilerTestLogger<UntypedDelegateMarshallingReporter>());

        Assert.Throws<ArgumentNullException>(() => reporter.Report(null!, new Names()));
        Assert.Throws<ArgumentNullException>(() => reporter.Report(ValidationTestData.Program(), null!));
    }

    private static void Report(ILogger<UntypedDelegateMarshallingReporter> logger, params (MethodInstanceModel Method, MethodInstanceModel[] Calls)[] methods) =>
        new UntypedDelegateMarshallingReporter(logger).Report(ReportedPrograms.Of(methods), new Names());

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
