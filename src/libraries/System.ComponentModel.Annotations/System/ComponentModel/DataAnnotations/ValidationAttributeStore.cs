// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// NetWasm adaptations: a type's and its properties' attributes, and its properties' names and types, come from the
// table the compiler builds (ValidatedPropertyTable) instead of TypeDescriptor. The table lists the properties that carry
// a ValidationAttribute or a DisplayAttribute; GetPropertyType alone asks it for the others' names and types, so only a
// program that reaches TryValidateProperty or ValidateProperty pays for them. A name the table does not list carries no
// attribute: the property paths check it through GetPropertyType first, and the other paths pass only listed names. A
// type the table does not name carries no validation or display attribute: it has no properties to validate, and a
// member name on it is taken as a property without attributes, of any type, since there is nothing to read the name or
// the type from.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace System.ComponentModel.DataAnnotations
{
    /// <summary>
    ///     Cache of <see cref="ValidationAttribute" />s
    /// </summary>
    /// <remarks>
    ///     This internal class serves as a cache of validation attributes and [Display] attributes.
    ///     It exists both to help performance as well as to abstract away the differences between
    ///     Reflection and TypeDescriptor.
    /// </remarks>
    internal sealed class ValidationAttributeStore
    {
        private readonly ConcurrentDictionary<Type, TypeStoreItem> _typeStoreItems = new();

        /// <summary>
        ///     Gets the singleton <see cref="ValidationAttributeStore" />
        /// </summary>
        internal static ValidationAttributeStore Instance { get; } = new ValidationAttributeStore();

        /// <summary>
        ///     Retrieves the type level validation attributes for the given type.
        /// </summary>
        /// <param name="validationContext">The context that describes the type.  It cannot be null.</param>
        /// <returns>The collection of validation attributes.  It could be empty.</returns>
        [RequiresUnreferencedCode("The Type of validationContext.ObjectType cannot be statically discovered.")]
        internal IEnumerable<ValidationAttribute> GetTypeValidationAttributes(ValidationContext validationContext)
        {
            EnsureValidationContext(validationContext);
            var item = GetTypeStoreItem(validationContext.ObjectType);
            return item.ValidationAttributes;
        }

        /// <summary>
        ///     Retrieves the <see cref="DisplayAttribute" /> associated with the given type.  It may be null.
        /// </summary>
        /// <param name="validationContext">The context that describes the type.  It cannot be null.</param>
        /// <returns>The display attribute instance, if present.</returns>
        [RequiresUnreferencedCode("The Type of validationContext.ObjectType cannot be statically discovered.")]
        internal DisplayAttribute? GetTypeDisplayAttribute(ValidationContext validationContext)
        {
            EnsureValidationContext(validationContext);
            var item = GetTypeStoreItem(validationContext.ObjectType);
            return item.DisplayAttribute;
        }

        /// <summary>
        ///     Retrieves the set of validation attributes for the property
        /// </summary>
        /// <param name="validationContext">The context that describes the property.  It cannot be null.</param>
        /// <returns>The collection of validation attributes.  It could be empty.</returns>
        [RequiresUnreferencedCode("The Type of validationContext.ObjectType cannot be statically discovered.")]
        internal IEnumerable<ValidationAttribute> GetPropertyValidationAttributes(ValidationContext validationContext)
        {
            EnsureValidationContext(validationContext);
            var typeItem = GetTypeStoreItem(validationContext.ObjectType);
            var item = typeItem.GetPropertyStoreItem(validationContext.MemberName!);
            return item.ValidationAttributes;
        }

        /// <summary>
        ///     Retrieves the <see cref="DisplayAttribute" /> associated with the given property
        /// </summary>
        /// <param name="validationContext">The context that describes the property.  It cannot be null.</param>
        /// <returns>The display attribute instance, if present.</returns>
        [RequiresUnreferencedCode("The Type of validationContext.ObjectType cannot be statically discovered.")]
        internal DisplayAttribute? GetPropertyDisplayAttribute(ValidationContext validationContext)
        {
            EnsureValidationContext(validationContext);
            var typeItem = GetTypeStoreItem(validationContext.ObjectType);
            var item = typeItem.GetPropertyStoreItem(validationContext.MemberName!);
            return item.DisplayAttribute;
        }

        /// <summary>
        ///     Retrieves the Type of the given property.
        /// </summary>
        /// <param name="validationContext">The context that describes the property.  It cannot be null.</param>
        /// <returns>The type of the specified property</returns>
        [RequiresUnreferencedCode("The Type of validationContext.ObjectType cannot be statically discovered.")]
        internal Type GetPropertyType(ValidationContext validationContext)
        {
            EnsureValidationContext(validationContext);
            var typeItem = GetTypeStoreItem(validationContext.ObjectType);
            return typeItem.GetPropertyType(validationContext.MemberName!);
        }

        /// <summary>
        ///     Determines whether or not a given <see cref="ValidationContext" />'s
        ///     <see cref="ValidationContext.MemberName" /> references a property on
        ///     the <see cref="ValidationContext.ObjectType" />.
        /// </summary>
        /// <param name="validationContext">The <see cref="ValidationContext" /> to check.</param>
        /// <returns><c>true</c> when the <paramref name="validationContext" /> represents a property, <c>false</c> otherwise.</returns>
        [RequiresUnreferencedCode("The Type of validationContext.ObjectType cannot be statically discovered.")]
        internal bool IsPropertyContext(ValidationContext validationContext)
        {
            EnsureValidationContext(validationContext);
            var typeItem = GetTypeStoreItem(validationContext.ObjectType);
            return typeItem.TryGetPropertyStoreItem(validationContext.MemberName!, out _);
        }

        /// <summary>
        ///     Retrieves the properties of the given type, in the order TypeDescriptor lists them.
        /// </summary>
        /// <param name="type">The type whose properties are needed.  It cannot be null.</param>
        /// <returns>The type's properties.  Empty for a type the table does not name.</returns>
        internal ValidatedProperty[] GetProperties(Type type) => GetTypeStoreItem(type).Properties;

        /// <summary>
        ///     Retrieves or creates the store item for the given type
        /// </summary>
        /// <param name="type">The type whose store item is needed.  It cannot be null</param>
        /// <returns>The type store item.  It will not be null.</returns>
        private TypeStoreItem GetTypeStoreItem(Type type)
        {
            Debug.Assert(type != null);

            return _typeStoreItems.GetOrAdd(type, AddTypeStoreItem);

            // NetWasm: the compiler's table, not TypeDescriptor, describes the type.
            static TypeStoreItem AddTypeStoreItem(Type type) => new TypeStoreItem(type, ValidatedPropertyTable.Of(type));
        }

        /// <summary>
        ///     Throws an ArgumentException of the validation context is null
        /// </summary>
        /// <param name="validationContext">The context to check</param>
        private static void EnsureValidationContext(ValidationContext validationContext)
        {
            ArgumentNullException.ThrowIfNull(validationContext);
        }

        /// <summary>
        ///     Private abstract class for all store items
        /// </summary>
        private abstract class StoreItem
        {
            internal StoreItem(Attribute[] attributes)
            {
                ValidationAttributes = attributes.OfType<ValidationAttribute>();
                DisplayAttribute = attributes.OfType<DisplayAttribute>().SingleOrDefault();
            }

            internal IEnumerable<ValidationAttribute> ValidationAttributes { get; }

            internal DisplayAttribute? DisplayAttribute { get; }
        }

        /// <summary>
        ///     Private class to store data associated with a type
        /// </summary>
        private sealed class TypeStoreItem : StoreItem
        {
            private readonly object _syncRoot = new object();
            private readonly Type _type;
            private readonly ValidatedType? _table;
            private Dictionary<string, PropertyStoreItem>? _propertyStoreItems;
            private Dictionary<string, Type>? _unattributedPropertyTypes;

            internal TypeStoreItem(Type type, ValidatedType? table)
                : base(table?.Attributes ?? [])
            {
                _type = type;
                _table = table;
            }

            internal ValidatedProperty[] Properties => _table?.Properties ?? [];

            internal PropertyStoreItem GetPropertyStoreItem(string propertyName)
            {
                // NetWasm: a name the table does not list carries no attribute. The property paths have checked it
                // through GetPropertyType, and the other paths pass only listed names.
                return TryGetPropertyStoreItem(propertyName, out PropertyStoreItem? item) ? item : PropertyStoreItem.Unattributed;
            }

            // NetWasm: the property's type, from the table's listed properties or, for another name, from the names and
            // types only this path asks the table for (ValidatedPropertyTable.UnattributedOf).
            internal Type GetPropertyType(string propertyName)
            {
                if (TryGetPropertyStoreItem(propertyName, out PropertyStoreItem? item))
                {
                    return item.PropertyType;
                }
                // A type the table does not name carries no validation or display attribute, so a name on it is taken as
                // a property without attributes, of any type (upstream would check the name and the value's type).
                if (_table is null)
                {
                    return PropertyStoreItem.Unattributed.PropertyType;
                }
                if (_unattributedPropertyTypes == null)
                {
                    lock (_syncRoot)
                    {
                        _unattributedPropertyTypes ??= CreateUnattributedPropertyTypes();
                    }
                }
                if (!_unattributedPropertyTypes.TryGetValue(propertyName, out Type? propertyType))
                {
                    throw new ArgumentException(SR.Format(SR.AttributeStore_Unknown_Property, _type.Name, propertyName),
                                                nameof(propertyName));
                }
                return propertyType;
            }

            internal bool TryGetPropertyStoreItem(string propertyName, [NotNullWhen(true)] out PropertyStoreItem? item)
            {
                if (string.IsNullOrEmpty(propertyName))
                {
                    throw new ArgumentNullException(nameof(propertyName));
                }

                if (_propertyStoreItems == null)
                {
                    lock (_syncRoot)
                    {
                        _propertyStoreItems ??= CreatePropertyStoreItems();
                    }
                }

                return _propertyStoreItems.TryGetValue(propertyName, out item);
            }

            private Dictionary<string, PropertyStoreItem> CreatePropertyStoreItems()
            {
                var propertyStoreItems = new Dictionary<string, PropertyStoreItem>();

                // NetWasm: the table's attributes are the property's own, as GetExplicitAttributes leaves them upstream.
                foreach (ValidatedProperty property in Properties)
                {
                    propertyStoreItems[property.Name] = new PropertyStoreItem(property.PropertyType, property.Attributes);
                }

                return propertyStoreItems;
            }

            private Dictionary<string, Type> CreateUnattributedPropertyTypes()
            {
                var propertyTypes = new Dictionary<string, Type>();
                foreach (ValidatedProperty property in ValidatedPropertyTable.UnattributedOf(_type) ?? [])
                {
                    propertyTypes[property.Name] = property.PropertyType;
                }
                return propertyTypes;
            }
        }

        /// <summary>
        ///     Private class to store data associated with a property
        /// </summary>
        private sealed class PropertyStoreItem : StoreItem
        {
            // NetWasm: a name the table does not list, which carries no attribute; on a type the table does not name, a
            // member of any type (any value can be assigned to object).
            internal static readonly PropertyStoreItem Unattributed = new PropertyStoreItem(typeof(object), []);

            internal PropertyStoreItem(Type propertyType, Attribute[] attributes)
                : base(attributes)
            {
                Debug.Assert(propertyType != null);
                PropertyType = propertyType;
            }

            internal Type PropertyType { get; }
        }
    }
}
