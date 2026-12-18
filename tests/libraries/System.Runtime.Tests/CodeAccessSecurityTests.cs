// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Runtime.Serialization;
using System.Security;
using System.Security.Permissions;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.CoreLib.Tests;

// System.Runtime's code access security types, which System.Security.Permissions 6.0 and later build on
// (CodeAccessPermission implements IStackWalk). As on .NET, a PermissionSet holds no permissions and grants every
// demand; Deny, PermitOnly and ConvertPermissionSet, which would restrict or translate them, are unsupported.
// Deny and ConvertPermissionSet carry a bare [Obsolete] besides the type's SYSLIB0003, as on .NET.
#pragma warning disable CS0612
public sealed class CodeAccessSecurityTests
{
#if DESKTOP_ORACLE
    private const string UnsupportedMessage = "Code Access Security is not supported on this platform.";
#else
    // NetWasm's SDK turns on System.Resources.UseSystemResourceKeys, as Blazor's does, so a message is its resource key.
    private const string UnsupportedMessage = "PlatformNotSupported_CAS";
#endif

    // The two values, by name, as System.Runtime's contract has them.
    [Test]
    [Arguments("None", 0)]
    [Arguments("Unrestricted", 1)]
    public async Task PermissionStateHasTheContractValues(string name, int value)
    {
        var state = Enum.Parse<PermissionState>(name);

        await Assert.That((int)state).IsEqualTo(value);
        await Assert.That(state.ToString()).IsEqualTo(name);
    }

    // Neither state puts permissions in the set, and adding, setting, finding or removing one leaves it empty.
    [Test]
    [Arguments(PermissionState.None)]
    [Arguments(PermissionState.Unrestricted)]
    public async Task APermissionSetHoldsNothingWhateverItsState(PermissionState state)
    {
        var set = new PermissionSet(state);

        await Assert.That(set.Count).IsEqualTo(0);
        await Assert.That(set.IsEmpty()).IsFalse();
        await Assert.That(set.IsUnrestricted()).IsFalse();
        await Assert.That(set.IsReadOnly).IsFalse();
        await Assert.That(set.IsSynchronized).IsFalse();
        await Assert.That(ReferenceEquals(set.SyncRoot, set)).IsTrue();
        await Assert.That(set.ContainsNonCodeAccessPermissions()).IsFalse();
        await Assert.That(set.GetEnumerator().MoveNext()).IsFalse();
        await Assert.That(set.ToXml()).IsNull();
        await Assert.That(set.GetPermission(typeof(InertPermission))).IsNull();
        await Assert.That(set.AddPermission(new InertPermission())).IsNull();
        await Assert.That(set.SetPermission(new InertPermission())).IsNull();
        await Assert.That(set.RemovePermission(typeof(InertPermission))).IsNull();
        await Assert.That(set.Count).IsEqualTo(0);
    }

    // Intersect and Union return no set, and no set is a subset of another, not even of itself.
    [Test]
    public async Task SetOperationsAnswerNothing()
    {
        var set = new PermissionSet(PermissionState.Unrestricted);
        var other = new PermissionSet(PermissionState.None);

        await Assert.That(set.Intersect(other)).IsNull();
        await Assert.That(set.Union(other)).IsNull();
        await Assert.That(set.Union(null)).IsNull();
        await Assert.That(set.IsSubsetOf(other)).IsFalse();
        await Assert.That(set.IsSubsetOf(set)).IsFalse();
        await Assert.That(set.IsSubsetOf(null)).IsFalse();
    }

    // Copy and the copy constructor give a new, empty PermissionSet, whatever they copy.
    [Test]
    public async Task ACopyIsANewEmptySet()
    {
        var set = new PermissionSet(PermissionState.Unrestricted);
        var copy = set.Copy();
        var constructed = new PermissionSet(set);
        var fromNull = new PermissionSet((PermissionSet?)null);

        await Assert.That(ReferenceEquals(copy, set)).IsFalse();
        await Assert.That(copy.GetType()).IsEqualTo(typeof(PermissionSet));
        await Assert.That(copy.Count).IsEqualTo(0);
        await Assert.That(constructed.Count).IsEqualTo(0);
        await Assert.That(fromNull.Count).IsEqualTo(0);
    }

    // Equals, GetHashCode and ToString are object's.
    [Test]
    public async Task ObjectMembersAreReferenceIdentity()
    {
        var set = new PermissionSet(PermissionState.None);
        var other = new PermissionSet(PermissionState.None);

        await Assert.That(set.Equals(set)).IsTrue();
        await Assert.That(set.Equals(other)).IsFalse();
        await Assert.That(set.Equals(null)).IsFalse();
        await Assert.That(set.GetHashCode()).IsEqualTo(set.GetHashCode());
        await Assert.That(set.ToString()).IsEqualTo("System.Security.PermissionSet");
    }

    // CopyTo, FromXml and OnDeserialization do nothing: the array and the element are as they were.
    [Test]
    public async Task CopyToFromXmlAndDeserializationLeaveTheirArgumentsAlone()
    {
        var set = new PermissionSet(PermissionState.None);
        var array = new object[] { "kept" };
        var element = new SecurityElement("PermissionSet");
        element.AddAttribute("class", "System.Security.PermissionSet");
        var xml = element.ToString();

        set.CopyTo(array, 0);
        set.FromXml(element);
        ((IDeserializationCallback)set).OnDeserialization(null);

        await Assert.That(array[0]).IsEqualTo("kept");
        await Assert.That(element.ToString()).IsEqualTo(xml);
        await Assert.That(set.Count).IsEqualTo(0);
    }

    // The stack-walk members that grant permissions return without throwing, through the class and the interface.
    [Test]
    public async Task AssertDemandAndRevertAssertGrantEverything()
    {
        var set = new PermissionSet(PermissionState.None);
        IStackWalk walk = set;

        set.Assert();
        set.Demand();
        walk.Assert();
        walk.Demand();
        PermissionSet.RevertAssert();

        await Assert.That(set.Count).IsEqualTo(0);
    }

    // The stack-walk members that would restrict permissions throw, through the class and the interface.
    [Test]
    public async Task DenyAndPermitOnlyAreUnsupported()
    {
        var set = new PermissionSet(PermissionState.Unrestricted);
        IStackWalk walk = set;

        var deny = Assert.Throws<PlatformNotSupportedException>(() => set.Deny());
        var permitOnly = Assert.Throws<PlatformNotSupportedException>(() => set.PermitOnly());
        var walkDeny = Assert.Throws<PlatformNotSupportedException>(() => walk.Deny());
        var walkPermitOnly = Assert.Throws<PlatformNotSupportedException>(() => walk.PermitOnly());

        await Assert.That(deny.Message).IsEqualTo(UnsupportedMessage);
        await Assert.That(permitOnly.Message).IsEqualTo(UnsupportedMessage);
        await Assert.That(walkDeny.Message).IsEqualTo(UnsupportedMessage);
        await Assert.That(walkPermitOnly.Message).IsEqualTo(UnsupportedMessage);
    }

    // Converting a serialized set between formats is unsupported, whatever the formats.
    [Test]
    public async Task ConvertPermissionSetIsUnsupported()
    {
        var convert = Assert.Throws<PlatformNotSupportedException>(() =>
            PermissionSet.ConvertPermissionSet("XML", [], "BINARY"));

        await Assert.That(convert.Message).IsEqualTo(UnsupportedMessage);
    }

    // Each public member forwards to its protected virtual hook, which a derived set can override.
    [Test]
    public async Task PublicMembersCallTheirOverridableHooks()
    {
        var set = new RecordingPermissionSet();
        var permission = new InertPermission();

        var added = set.AddPermission(permission);
        var replaced = set.SetPermission(permission);
        var found = set.GetPermission(typeof(InertPermission));
        var removed = set.RemovePermission(typeof(InertPermission));
        var enumerator = set.GetEnumerator();
        var first = enumerator.MoveNext() ? enumerator.Current : null;

        await Assert.That(set.Calls).IsEqualTo("Add,Set,Get,Remove,Enumerate");
        await Assert.That(ReferenceEquals(added, permission)).IsTrue();
        await Assert.That(ReferenceEquals(replaced, permission)).IsTrue();
        await Assert.That(ReferenceEquals(found, set.Last)).IsTrue();
        await Assert.That(ReferenceEquals(removed, set.Last)).IsTrue();
        await Assert.That(ReferenceEquals(first, set.Last)).IsTrue();
        await Assert.That(set.Count).IsEqualTo(1);
    }

    // A permission that walks the stack, as System.Security.Permissions' CodeAccessPermission does.
    [Test]
    public async Task AUserTypeImplementsIStackWalk()
    {
        IStackWalk walk = new InertPermission();

        walk.Assert();
        walk.Demand();
        walk.Deny();
        walk.PermitOnly();

        await Assert.That(((InertPermission)walk).Walks).IsEqualTo(4);
    }

    // A permission that counts its stack walks and grants every demand.
    private sealed class InertPermission : IPermission, IStackWalk
    {
        public int Walks { get; private set; }

        public IPermission Copy() => new InertPermission();

        public void Demand() => Walks++;

        public IPermission? Intersect(IPermission? target) => null;

        public bool IsSubsetOf(IPermission? target) => true;

        public IPermission? Union(IPermission? target) => this;

        public void FromXml(SecurityElement e) { }

        public SecurityElement? ToXml() => null;

        public void Assert() => Walks++;

        public void Deny() => Walks++;

        public void PermitOnly() => Walks++;
    }

    // A set that records which hook each public member called, and holds the last permission it was given.
    private sealed class RecordingPermissionSet() : PermissionSet(PermissionState.None)
    {
        private string _calls = "";

        public string Calls => _calls.TrimStart(',');

        public IPermission? Last { get; private set; }

        public override int Count => Last is null ? 0 : 1;

        protected override IPermission? AddPermissionImpl(IPermission? perm) => Record("Add", Last = perm);

        protected override IPermission? SetPermissionImpl(IPermission? perm) => Record("Set", Last = perm);

        protected override IPermission? GetPermissionImpl(Type? permClass) => Record("Get", Last);

        protected override IPermission? RemovePermissionImpl(Type? permClass) => Record("Remove", Last);

        protected override IEnumerator GetEnumeratorImpl()
        {
            Record("Enumerate", null);
            return new object?[] { Last }.GetEnumerator();
        }

        private IPermission? Record(string call, IPermission? result)
        {
            _calls += "," + call;
            return result;
        }
    }
}
