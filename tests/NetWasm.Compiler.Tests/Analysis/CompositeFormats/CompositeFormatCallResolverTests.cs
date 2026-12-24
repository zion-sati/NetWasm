// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats;

public sealed class CompositeFormatCallResolverTests
{
    private static readonly CompositeFormatCall One = new(1, Provider: false);

    private readonly Program _program = new();

    [Fact]
    public void AFormatOrABuildersAppendIsTheCall()
    {
        var format = _program.Add("Format", One, FormatMethods.Text);
        var append = _program.Add("AppendFormat", One with { Builder = true }, FormatMethods.Builder);

        Assert.Equal(One, Resolve(format));
        Assert.Equal(One with { Builder = true }, Resolve(append, CilOperation.CallVirtual));
        Assert.Empty(_program.Read);
    }

    [Fact]
    public void AForwarderMakesTheCallItReaches()
    {
        var target = _program.Add("Format", One, FormatMethods.Text);
        for (var forwarders = 1; forwarders <= 5; forwarders++)
        {
            target = _program.Forward($"Forward{forwarders}", One, target);
            Assert.Equal(forwarders <= 4 ? One : null, Resolve(target));
        }
    }

    [Fact]
    public void AForwarderOfAnotherShapeOrToNoFormatMakesNone()
    {
        Assert.Null(Resolve(_program.Forward("Fewer", One, _program.Add("Format", new(2, Provider: false), FormatMethods.Text))));
        Assert.Null(Resolve(_program.Forward("Appends", One, _program.Add("AppendFormat", One with { Builder = true }, FormatMethods.Builder))));
        Assert.Null(Resolve(_program.Forward("Other", One, _program.Add("Concat", null, FormatMethods.Text))));
        Assert.Null(Resolve(_program.Forward("Nothing", One, null)));
        Assert.Null(Resolve(_program.Add("Unreadable", One, FormatMethods.Resources)));
    }

    [Fact]
    public void AFormatNamedElsewhereIsReadAsAForwarder()
    {
        Assert.Null(Resolve(_program.Add("Format", One, FormatMethods.Resources)));
        Assert.Null(Resolve(_program.Add("Concat", One, FormatMethods.Text)));
        Assert.Equal(2, _program.Read.Count);
    }

    [Fact]
    public void AForwarderWithAHandlerMakesNone()
    {
        var forwarder = _program.Forward("Guarded", One, _program.Add("Format", One, FormatMethods.Text));
        _program.Bodies[forwarder.Definition.Key] = _program.Bodies[forwarder.Definition.Key] with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
        };

        Assert.Null(Resolve(forwarder));
    }

    // Recognized in the body past the branches the switches decide, and passed on by a forwarder to it.
    [Fact]
    public void AKeyJoinIsACallOfKeys()
    {
        var keys = _program.Forward("Keys", One, null);
        _program.Joins.Add(keys.Definition.Key);

        Assert.Equal(One with { Keys = true }, Resolve(keys));
        Assert.Equal(One with { Keys = true }, Resolve(_program.Forward("Forward", One, keys)));
    }

    [Fact]
    public void AMethodIsReadOnce()
    {
        var forwarder = _program.Forward("Forward", One, _program.Add("Format", One, FormatMethods.Text));
        var resolver = Resolver();

        Assert.Equal(One, resolver.Resolve(Call(forwarder)));
        Assert.Equal(One, resolver.Resolve(Call(forwarder)));
        Assert.Single(_program.Read);
    }

    [Fact]
    public void AnyOtherInstructionIsNone()
    {
        Assert.Null(Resolver().Resolve(new(0, 1, CilOperation.LoadNull, new CilOperand.None())));
        Assert.Null(Resolver().Resolve(new(0, 1, CilOperation.Call, new CilOperand.None())));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!));
    }

    private CompositeFormatCall? Resolve(MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        Resolver().Resolve(Call(method, operation));

    private static CilInstruction Call(MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        new(0, 1, operation, new CilOperand.MethodInstance(method));

    private CompositeFormatCallResolver Resolver() => new(new OperandMethods(), _program, _program, _program, _program, _program);

    // Methods with the shape each is given; a forwarder's body, once pruned, names the method it passes its parameters to.
    private sealed class Program : ICalleeMethodBodyReader, ISwitchDecidedBranchPruner, IFormatShapeReader, IKeyJoinRecognizer, IFormatForwardReader
    {
        private readonly Dictionary<EntityKey, CompositeFormatCall?> _shapes = [];
        private readonly Dictionary<EntityKey, MethodInstanceModel?> _targets = [];

        public Dictionary<EntityKey, CilMethodBody> Bodies { get; } = [];

        public HashSet<EntityKey> Joins { get; } = [];

        public List<EntityKey> Read { get; } = [];

        public MethodInstanceModel Add(string name, CompositeFormatCall? shape, CliTypeIdentity owner)
        {
            var method = FormatMethods.Method(name, owner);
            method = method with { Definition = method.Definition with { Key = new(FormatMethods.Assembly, 0x06000001 + _shapes.Count) } };
            _shapes.Add(method.Definition.Key, shape);
            return method;
        }

        public MethodInstanceModel Forward(string name, CompositeFormatCall shape, MethodInstanceModel? target)
        {
            var method = Add(name, shape, FormatMethods.Resources);
            Bodies.Add(method.Definition.Key, FormatMethods.Body(FormatMethods.Return) with { Method = method.Definition });
            _targets.Add(method.Definition.Key, target);
            return method;
        }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) => throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Read.Add(method.Definition.Key);
            return Bodies.TryGetValue(method.Definition.Key, out body);
        }

        public CilMethodBody Prune(CilMethodBody body) => body with { MaxStack = 1 };

        CompositeFormatCall? IFormatShapeReader.Read(MethodInstanceModel method) => _shapes[method.Definition.Key];

        public bool Recognizes(CilMethodBody body, CompositeFormatCall shape)
        {
            Assert.Equal(1, body.MaxStack);
            return Joins.Contains(body.Method.Key);
        }

        MethodInstanceModel? IFormatForwardReader.Read(CilMethodBody body, CompositeFormatCall shape)
        {
            Assert.Equal(1, body.MaxStack);
            return _targets[body.Method.Key];
        }
    }
}
