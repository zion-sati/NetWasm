// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Security/SecurityRuleSet.cs

namespace System.Security
{
    public enum SecurityRuleSet : byte
    {
        None = 0,
        Level1 = 1,    // v2.0 transparency model
        Level2 = 2,    // v4.0 transparency model
    }
}
