// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Metadata.Tests.CallReplacements;

public sealed class CallReplacementResolverTests : IDisposable
{
    private readonly ReplacementProgram _program = new();

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData("Construct", "New", "Better")]
    [InlineData("Call", "Number", "Better")]
    [InlineData("Call", "Number", "Visible")]
    [InlineData("InGeneric", "New", "Better")]
    [InlineData("Strings", "Text", "Better")]
    [InlineData("Value", "Value", "Better")]
    public void AcceptsAMethodWithTheCallsArgumentsAndResult(string method, string target, string type)
    {
        var replacement = _program.Replace(method, target, type);

        var resolved = Assert.Single(_program.Resolve(replacement));

        Assert.Equal(new(new("App"), replacement.Caller.MetadataToken), resolved.Key.Caller);
        Assert.Equal(replacement.IlOffset, resolved.Key.IlOffset);
        Assert.Equal(new(new("Better"), replacement.Target.MetadataToken), resolved.Value);
    }

    [Fact]
    public void AcceptsSeveralSitesOfOneMethod() =>
        Assert.Equal(2, _program.Resolve(_program.Replace("Twice", "Number"), _program.Replace("Twice", "Number", index: 1)).Count);

    [Fact]
    public void RejectsASiteReplacedTwice() => Fails("the list replaces it twice",
        _program.Replace("Construct", "New"), _program.Replace("Construct", "New"));

    [Theory]
    [InlineData("Receiver", "no call or newobj instruction starts there")]
    [InlineData("Constructed", "the replaced call names a generic method or a member of a constructed type")]
    [InlineData("ConstructedStatic", "the replaced call names a generic method or a member of a constructed type")]
    [InlineData("GenericMethod", "the replaced call names a generic method or a member of a constructed type")]
    public void RejectsACallItCannotReplace(string method, string problem) => Fails(problem, _program.Replace(method, "Number"));

    [Theory]
    [InlineData("Construct", "Number", "does not take the arguments of the replaced call")]
    [InlineData("Call", "Other", "does not take the arguments of the replaced call")]
    [InlineData("Call", "Wider", "returns")]
    [InlineData("Twice", "Wider", "returns")]
    public void RejectsAMethodOfAnotherShape(string method, string target, string problem) =>
        Fails(problem, _program.Replace(method, target));

    [Theory]
    [InlineData("Number", "Instances", "the called method must be static")]
    [InlineData("Typed", "Better", "the called method and its type must not be generic")]
    [InlineData("Number", "Typed`1", "the called method and its type must not be generic")]
    [InlineData("Hidden", "Better", "the called method and its type must be public")]
    [InlineData("Number", "NotPublic", "the called method and its type must be public")]
    [InlineData("Number", "Inner", "the called method and its type must be public")]
    public void RejectsAMethodNotEveryAssemblyMayCall(string target, string type, string problem) =>
        Fails(problem, _program.Replace("Call", target, type));

    [Fact]
    public void RejectsAnOffsetInsideAnInstruction()
    {
        var replacement = _program.Replace("Construct", "New");
        Fails("no call or newobj instruction starts there", replacement with { IlOffset = replacement.IlOffset + 1 });
    }

    [Fact]
    public void RejectsAListForAnotherBuild()
    {
        var replacement = _program.Replace("Construct", "New");
        Fails("the list was made for another build, for 'memory/App.dll' is module version",
            replacement with { Caller = replacement.Caller with { ModuleVersion = Guid.Empty } });
        Fails("the list was made for another build, for 'memory/Better.dll' is module version",
            replacement with { Target = replacement.Target with { ModuleVersion = Guid.Empty } });
    }

    [Fact]
    public void RejectsAnAssemblyTheProgramLacks()
    {
        var replacement = _program.Replace("Construct", "New");
        Fails("its assembly is not in the compilation", replacement with { Target = replacement.Target with { Assembly = "Absent" } });
    }

    [Theory]
    [InlineData(0x06000000)]
    [InlineData(0x06ffffff)]
    [InlineData(0x02000002)]
    public void RejectsATokenOfNoMethod(int token)
    {
        var replacement = _program.Replace("Construct", "New");
        Fails("the token names no method definition", replacement with { Target = replacement.Target with { MetadataToken = token } });
    }

    [Fact]
    public void RejectsAMethodWithoutABody()
    {
        var replacement = _program.Replace("Construct", "New");
        Fails("the method has no body", replacement with { Target = _program.Method("Lib", "Bodiless", "Run") });
    }

    // Reported by the reader above as no replaceable call; a caller that decides otherwise still gets no receiver.
    [Fact]
    public void ASignatureWithAReceiverDoesNotFit()
    {
        var replacement = _program.Replace("Call", "Number");
        var target = Instance(replacement.Target);

        var error = Assert.Throws<CompilerException>(() => new CallReplacementSignatureValidator().Validate(
            replacement, Instance(_program.Method("Lib", "Old", "Instance")), constructs: false, target));

        Assert.Contains("the replaced call has a receiver", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    // One type has several identity objects when they differ in how the stack stores it.
    [Fact]
    public void ComparesTypesByIdentity()
    {
        var replacement = _program.Replace("Call", "Number");
        var target = Instance(replacement.Target);
        var result = target.Signature.ReturnSignatureType;
        var other = target with { Signature = target.Signature with { ReturnSignatureType = result.WithStackStorageType(CliTypeIdentity.Primitive("i4", CliValueKind.I4)) } };

        Assert.NotSame(result, other.Signature.ReturnSignatureType);
        new CallReplacementSignatureValidator().Validate(
            replacement, Instance(_program.Method("Lib", "Old", "Make")), constructs: false, other);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var replacement = _program.Replace("Call", "Number");
        var method = Instance(replacement.Target);
        var signatures = new CallReplacementSignatureValidator();
        Assert.Throws<ArgumentNullException>(() => signatures.Validate(null!, method, false, method));
        Assert.Throws<ArgumentNullException>(() => signatures.Validate(replacement, null!, false, method));
        Assert.Throws<ArgumentNullException>(() => signatures.Validate(replacement, method, false, null!));
        var methods = new Methods();
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolverFactory(null!));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolverFactory(methods).Create(null!));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementMethodFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new ReplacedCallReader(null!));
        var definitions = new CallReplacementMethodFinder(new Dictionary<string, ManagedAssembly>());
        var calls = new ReplacedCallReader(new RawCilInstructionReader(new RawCilBranchTargetReader()));
        var targets = new CallReplacementTargetValidator();
        var instances = MetadataCapabilityTestData.MethodInstances(_program.Snapshot);
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolver(null!, calls, targets, signatures, instances));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolver(definitions, null!, targets, signatures, instances));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolver(definitions, calls, null!, signatures, instances));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolver(definitions, calls, targets, null!, instances));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementResolver(definitions, calls, targets, signatures, null!));
    }

    private MethodInstanceModel Instance(CallReplacementMethod method) => MetadataCapabilityTestData.MethodInstances(_program.Snapshot)
        .ResolveMethodInstance(new(method.Assembly), method.MetadataToken, "test", 0);

    private void Fails(string problem, params CallReplacement[] replacements)
    {
        var error = Assert.Throws<CompilerException>(() => _program.Resolve(replacements));
        Assert.Equal(DiagnosticCode.InvalidCallReplacement, error.Diagnostic.Code);
        Assert.Contains(problem, error.Diagnostic.Message, StringComparison.Ordinal);
    }

    private sealed class Methods : IMethodInstanceResolverFactory
    {
        public IMethodInstanceResolver Create(MetadataCompilationSnapshot snapshot) => throw new InvalidOperationException();
    }
}
