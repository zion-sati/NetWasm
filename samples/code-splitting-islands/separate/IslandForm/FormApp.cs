// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;

// The form island as an application of its own.
public static partial class FormApp
{
    [JSExport]
    public static string MountForm(string elementId) => FormIsland.Mount(elementId);

    [JSExport]
    public static string SubmitOrder(string email, string product, string quantity) =>
        FormIsland.Submit(email, product, quantity);
}
