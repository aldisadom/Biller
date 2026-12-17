using AwesomeAssertions;
using System.Reflection;

namespace xUnitTests.Application.MappingProfiles;

public class MappingTestHelper
{
    public enum MapStyle
    {
        UsedAllFrom,
        MappedAllTo
    }

    public static void TestMapp<T1, T2>(T1 from, T2 to, MapStyle style, HashSet<string>? ignoreProps = null)
    {
        to.Should().NotBeNull();
        //Assert
        var fromProps = typeof(T1).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var toProps = typeof(T2).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        Func<object?, bool> isDefault = value =>
        {
            if (value == null)
                return true;

            var type = value.GetType();
            if (type.IsValueType)
                return value.Equals(Activator.CreateInstance(type));

            if (type == typeof(string))
                return string.IsNullOrEmpty((string)value);

            return false;
        };

        // MappedAllTo: every target property is set from the source. UsedAllFrom: every source property reaches the target.
        var checkedProps = style == MapStyle.MappedAllTo ? toProps : fromProps;

        foreach (var checkedProp in checkedProps)
        {
            if (ignoreProps != null && ignoreProps.Contains(checkedProp.Name))
                continue;

            var fromProp = fromProps.FirstOrDefault(p => p.Name == checkedProp.Name && p.PropertyType == checkedProp.PropertyType);
            var toProp = toProps.FirstOrDefault(p => p.Name == checkedProp.Name && p.PropertyType == checkedProp.PropertyType);
            fromProp.Should().NotBeNull($"Property '{checkedProp.Name}' should exist in source type.");
            toProp.Should().NotBeNull($"Property '{checkedProp.Name}' should exist in target type.");

            var fromValue = fromProp!.GetValue(from);
            var toValue = toProp!.GetValue(to);

            fromValue.Should().NotBeNull();
            toValue.Should().NotBeNull();

            isDefault(fromValue).Should().BeFalse($"Property '{checkedProp.Name}' in source should not be default.");
            isDefault(toValue).Should().BeFalse($"Property '{checkedProp.Name}' in target should not be default.");
            toValue.Should().BeEquivalentTo(fromValue, $"Property '{checkedProp.Name}' should have equivalent value.");
        }
    }
}
