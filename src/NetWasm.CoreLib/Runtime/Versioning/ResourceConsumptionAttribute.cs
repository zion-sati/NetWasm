// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/Versioning/ResourceConsumptionAttribute.cs

using System.Diagnostics;

namespace System.Runtime.Versioning
{
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor, Inherited = false)]
    [Conditional("RESOURCE_ANNOTATION_WORK")]
    public sealed class ResourceConsumptionAttribute : Attribute
    {
        public ResourceScope ResourceScope { get; }
        public ResourceScope ConsumptionScope { get; }

        public ResourceConsumptionAttribute(ResourceScope resourceScope)
        {
            ResourceScope = resourceScope;
            ConsumptionScope = resourceScope;
        }

        public ResourceConsumptionAttribute(ResourceScope resourceScope, ResourceScope consumptionScope)
        {
            ResourceScope = resourceScope;
            ConsumptionScope = consumptionScope;
        }
    }
}
