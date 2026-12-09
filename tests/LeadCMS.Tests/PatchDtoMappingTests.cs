// <copyright file="PatchDtoMappingTests.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.Reflection;
using AutoMapper;
using AutoMapper.Internal;
using LeadCMS.Configuration;
using LeadCMS.Infrastructure;

namespace LeadCMS.Tests;

/// <summary>
/// A PATCH DTO declares its value-type members nullable so that a member left out of the request
/// can be told apart from one set to its default. These tests map a PATCH DTO onto an entity and
/// check that the members the request left out keep their stored values.
/// </summary>
public class PatchDtoMappingTests
{
    private static readonly IMapper Mapper = new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfiles>()).CreateMapper();

    [Fact]
    public void ContentTypePatch_WithoutFormat_KeepsStoredFormat()
    {
        var contentType = new ContentType
        {
            Uid = "blog-post",
            Format = ContentFormat.MDX,
            SupportsComments = true,
            SupportsCoverImage = true,
            SupportsSEO = false,
        };

        Mapper.Map(new ContentTypeUpdateDto { SupportsSEO = true }, contentType);

        contentType.Format.Should().Be(ContentFormat.MDX);
        contentType.SupportsComments.Should().BeTrue();
        contentType.SupportsCoverImage.Should().BeTrue();
        contentType.SupportsSEO.Should().BeTrue();
    }

    [Fact]
    public void Patch_WithNullForMemberTheDtoDoesNotDeclare_KeepsStoredValue()
    {
        var order = new Order();
        var orderItem = new OrderItem { ProductName = "Original", Order = order, Source = "admin" };
        var patch = new OrderItemUpdateDto { ProductName = "Renamed" };
        patch.NullProperties.Add("order");
        patch.NullProperties.Add("source");

        Mapper.Map(patch, orderItem);

        orderItem.ProductName.Should().Be("Renamed");
        orderItem.Order.Should().BeSameAs(order);
        orderItem.Source.Should().Be("admin");
    }

    [Fact]
    public void Patch_WithNulls_ClearsOnlyMembersTheDtoDeclares()
    {
        var contact = new Contact();
        var order = new Order { AffiliateName = "partner", Contact = contact, ContactIp = "10.0.0.1" };
        var patch = new OrderUpdateDto();
        patch.NullProperties.Add("affiliateName");
        patch.NullProperties.Add("contact");
        patch.NullProperties.Add("contactIp");

        Mapper.Map(patch, order);

        order.AffiliateName.Should().BeNull();
        order.Contact.Should().BeSameAs(contact);
        order.ContactIp.Should().Be("10.0.0.1");
    }

    [Fact]
    public void PatchDtos_WithoutValueTypeMember_KeepStoredValue()
    {
        var patchTypeMaps = Mapper.ConfigurationProvider.Internal().GetAllTypeMaps()
            .Where(map => typeof(IPatchDto).IsAssignableFrom(map.SourceType))
            .Where(map => HasParameterlessConstructor(map.SourceType) && HasParameterlessConstructor(map.DestinationType));

        var checkedMembers = new List<string>();
        var overwrittenMembers = new List<string>();

        foreach (var typeMap in patchTypeMaps)
        {
            var omittedSource = Activator.CreateInstance(typeMap.SourceType)!;

            foreach (var propertyMap in typeMap.PropertyMaps)
            {
                if (propertyMap.Ignored || propertyMap.DestinationMember is not PropertyInfo { CanWrite: true } destinationProperty)
                {
                    continue;
                }

                var valueType = Nullable.GetUnderlyingType(propertyMap.SourceType);
                if (valueType == null || valueType != destinationProperty.PropertyType)
                {
                    continue;
                }

                // A member the DTO initialises to a value is never left out, so there is nothing to keep.
                if (propertyMap.SourceMember is not PropertyInfo sourceProperty || sourceProperty.GetValue(omittedSource) != null)
                {
                    continue;
                }

                var storedValue = NonDefaultValue(valueType);
                if (storedValue == null)
                {
                    continue;
                }

                var member = $"{typeMap.SourceType.Name}.{propertyMap.DestinationName} -> {typeMap.DestinationType.Name}.{destinationProperty.Name}";
                checkedMembers.Add(member);

                var destination = Activator.CreateInstance(typeMap.DestinationType)!;
                destinationProperty.SetValue(destination, storedValue);

                Mapper.Map(omittedSource, destination, typeMap.SourceType, typeMap.DestinationType);

                var mappedValue = destinationProperty.GetValue(destination);
                if (!Equals(mappedValue, storedValue))
                {
                    overwrittenMembers.Add($"{member}: stored {storedValue}, became {mappedValue}");
                }
            }
        }

        checkedMembers.Should().Contain("ContentTypeUpdateDto.Format -> ContentType.Format", "the sweep has to reach the members it guards");
        overwrittenMembers.Should().BeEmpty("a member left out of a PATCH must keep its stored value");
    }

    private static bool HasParameterlessConstructor(Type type)
    {
        return !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null;
    }

    private static object? NonDefaultValue(Type type)
    {
        if (type.IsEnum)
        {
            return Enum.GetValues(type).Cast<object>().FirstOrDefault(value => Convert.ToInt64(value) != 0);
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Boolean => true,
            TypeCode.Byte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 or TypeCode.Decimal or TypeCode.Double or TypeCode.Single
                => Convert.ChangeType(7, type),
            TypeCode.DateTime => new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc),
            _ => null,
        };
    }
}
