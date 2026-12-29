using System.Globalization;
using System.Runtime.CompilerServices;

namespace HomeUtilities.ViewModels.Tests;

/// <summary>The expected texts use "." as the decimal separator: the tests must not depend on the PC's number format.</summary>
internal static class TestCulture
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }
}
