// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class JavaScriptErrorConstructorRecorderTests
{
    private const string Exception = "System.Runtime.InteropServices.JavaScript.JSException";
    private static readonly CliTypeIdentity Text =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Handle = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    private readonly ExpansionSession _closure = new();
    private readonly CountedFailureRooter _rooter = new();

    [Fact]
    public void ReachingTheErrorConstructorMayRootTheOfferOnce()
    {
        var types = new Types(Exception, (".ctor", [Text]), ("Create", [Text, Handle]), (".ctor", [Handle, Handle]),
            (".ctor", [Text, Text]), (".ctor", [Text, Handle]));
        var recorder = new JavaScriptErrorConstructorRecorder(types, types, _rooter);

        recorder.Record(_closure.Session, types.Instance(4));
        recorder.Record(_closure.Session, types.Instance(4));

        Assert.True(_closure.Ledger.ProducesJavaScriptErrors);
        Assert.Equal(1, _rooter.Roots);
    }

    // The type is looked up only for a constructor of the shape, and once.
    [Fact]
    public void AnotherTypesConstructorOfTheShapeBuildsNoError()
    {
        var types = new Types(Exception, (".ctor", [Text, Handle]));
        var other = new Types("Test.Failure", ("Create", [Text, Handle]), (".ctor", []), (".ctor", [Handle, Handle]),
            (".ctor", [Text, Text]), (".ctor", [Text, Handle]));
        var recorder = new JavaScriptErrorConstructorRecorder(types, types, _rooter);

        for (var method = 0; method < 4; method++) recorder.Record(_closure.Session, other.Instance(method));
        Assert.Equal(0, types.Lookups);
        recorder.Record(_closure.Session, other.Instance(4));
        recorder.Record(_closure.Session, other.Instance(4));

        Assert.Equal(1, types.Lookups);
        Assert.False(_closure.Ledger.ProducesJavaScriptErrors);
        Assert.Equal(0, _rooter.Roots);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var types = new Types(Exception, (".ctor", [Text, Handle]));
        var recorder = new JavaScriptErrorConstructorRecorder(types, types, _rooter);
        Assert.Throws<ArgumentNullException>(() => recorder.Record(null!, types.Instance(0)));
        Assert.Throws<ArgumentNullException>(() => recorder.Record(_closure.Session, null!));
    }

    // One type and its methods, in order.
    private sealed class Types : ITypeFinder, IMethodRepository
    {
        private readonly TypeDefinitionModel _type;
        private readonly ImmutableArray<MethodDefinitionModel> _methods;

        public Types(string name, params (string Name, CliTypeIdentity[] Parameters)[] methods)
        {
            var assembly = new AssemblyIdentity(name);
            var key = new EntityKey(assembly, 0x02000001);
            _methods = [.. methods.Select((method, index) => new MethodDefinitionModel(new EntityKey(assembly, 0x06000001 + index), key,
                method.Name, false, new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. method.Parameters]), 1))];
            _type = new(key, "", name, false, [], [.. _methods.Select(method => method.Key)]);
        }

        public int Lookups { get; private set; }

        public MethodInstanceModel Instance(int method) => new(_methods[method],
            CliTypeIdentity.Named(_type.Key.Assembly, "", _type.Name, isValueType: false), [], _methods[method].Signature);

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Assert.Equal(_type.Name, fullName);
            Lookups++;
            return _type;
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods.Single(method => method.Key == key);
    }
}
