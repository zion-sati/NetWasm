// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Wasm.Tests.InteropImportFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

// Which host imports a program's JavaScript boundaries call: strings crossing in either direction need the string
// imports, strings and objects need the release of a handle, a subscription needs the release of one.
public sealed class InteropImportNeedsReaderTests
{
    private readonly InteropImportNeedsReader _reader = new(new RequestedExportMethodSelector());

    [Fact]
    public void ARequestWithoutBoundariesNeedsNothing() =>
        AssertNeeds(Request(), boundary: true, strings: false, objects: false, subscriptions: false);

    [Fact]
    public void ANullRequestIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, useJavaScriptExportBoundary: true));

    [Fact]
    public void AStringImportResultNeedsStrings() =>
        AssertNeeds(Request(import: Import(StringType)), boundary: false, strings: true, objects: false, subscriptions: false);

    [Fact]
    public void AnAsyncImportSettlingWithAStringNeedsStrings() =>
        AssertNeeds(Request(import: Import(TaskOfStringType)), boundary: false, strings: true, objects: false, subscriptions: false);

    [Fact]
    public void AnImportOfScalarsNeedsNothing() =>
        AssertNeeds(Request(import: Import(IntType, IntType)), boundary: false, strings: false, objects: false, subscriptions: false);

    // An import's string argument is read from managed memory by the host; only its result crosses as a handle.
    [Fact]
    public void AStringArgumentOfAnImportNeedsNothing() =>
        AssertNeeds(Request(import: Import(IntType, StringType)), boundary: false, strings: false, objects: false, subscriptions: false);

    [Fact]
    public void AnObjectResultNeedsObjects() =>
        AssertNeeds(Request(import: Import(ObjectType)), boundary: false, strings: false, objects: true, subscriptions: false);

    [Fact]
    public void AJSObjectResultNeedsObjects() =>
        AssertNeeds(Request(import: Import(JSObjectType)), boundary: false, strings: false, objects: true, subscriptions: false);

    [Fact]
    public void AJSObjectArgumentNeedsObjects() =>
        AssertNeeds(Request(import: Import(IntType, JSObjectType)), boundary: false, strings: false, objects: true, subscriptions: false);

    [Fact]
    public void ASubscriptionResultNeedsASubscriptionAndAHandle() =>
        AssertNeeds(Request(import: Import(SubscriptionType)), boundary: false, strings: false, objects: true, subscriptions: true);

    // An async import's subscription settles through a handle, but only a direct result is released as a subscription.
    [Fact]
    public void AnAsyncSubscriptionResultNeedsAHandleNotASubscription() =>
        AssertNeeds(Request(import: Import(TaskOfSubscriptionType)), boundary: false, strings: false, objects: true, subscriptions: false);

    [Fact]
    public void AHostCallbackTakingAStringNeedsStrings() =>
        AssertNeeds(Request(callback: Callback(StringType)), boundary: false, strings: true, objects: false, subscriptions: false);

    [Fact]
    public void AHostCallbackOfScalarsNeedsNothing() =>
        AssertNeeds(Request(callback: Callback(IntType)), boundary: false, strings: false, objects: false, subscriptions: false);

    [Fact]
    public void AnExportTakingAStringNeedsStringsAtTheJavaScriptBoundary() =>
        AssertNeeds(Request(export: Method(0x06000050, VoidType, StringType)), boundary: true, strings: true, objects: false, subscriptions: false);

    [Fact]
    public void AnExportReturningAStringNeedsStringsAtTheJavaScriptBoundary() =>
        AssertNeeds(Request(export: Method(0x06000050, StringType)), boundary: true, strings: true, objects: false, subscriptions: false);

    [Fact]
    public void AnExportTakingAJSObjectNeedsObjectsAtTheJavaScriptBoundary() =>
        AssertNeeds(Request(export: Method(0x06000050, VoidType, JSObjectType)), boundary: true, strings: false, objects: true, subscriptions: false);

    [Fact]
    public void AnExportReturningAJSObjectNeedsObjectsAtTheJavaScriptBoundary() =>
        AssertNeeds(Request(export: Method(0x06000050, JSObjectType)), boundary: true, strings: false, objects: true, subscriptions: false);

    [Fact]
    public void AnExportOfScalarsNeedsNothingAtTheJavaScriptBoundary() =>
        AssertNeeds(Request(export: Method(0x06000050, IntType, IntType)), boundary: true, strings: false, objects: false, subscriptions: false);

    [Theory]
    [InlineData("string-parameter")]
    [InlineData("string-result")]
    [InlineData("object-parameter")]
    [InlineData("object-result")]
    public void AnExportNeedsNothingWithoutTheJavaScriptBoundary(string shape)
    {
        var export = shape switch
        {
            "string-parameter" => Method(0x06000050, VoidType, StringType),
            "string-result" => Method(0x06000050, StringType),
            "object-parameter" => Method(0x06000050, VoidType, JSObjectType),
            _ => Method(0x06000050, JSObjectType),
        };

        AssertNeeds(Request(export: export), boundary: false, strings: false, objects: false, subscriptions: false);
    }

    private void AssertNeeds(WasmEmissionRequest request, bool boundary, bool strings, bool objects, bool subscriptions) =>
        Assert.Equal(new InteropImportNeeds(strings, objects, subscriptions), _reader.Read(request, boundary));
}
