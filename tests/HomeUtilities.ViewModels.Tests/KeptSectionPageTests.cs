using System.Text.RegularExpressions;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;

namespace HomeUtilities.ViewModels.Tests;

/// <summary>The pages of the menu sections are kept (T-061).</summary>
public class KeptSectionPageTests
{
    private static readonly DateOnly Today = new(2026, 10, 23);

    [Theory]
    [InlineData("Overview")]
    [InlineData("Properties")]
    [InlineData("Suppliers")]
    [InlineData("Readings")]
    [InlineData("Charges")]
    [InlineData("Bills")]
    [InlineData("Payments")]
    [InlineData("Reports")]
    [InlineData("Help")]
    [InlineData("Settings")]
    public void SectionPagesAreNotRegisteredInTheContainer(string section)
    {
        // A registered page is taken from the container by Shell and built again on every return.
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "HomeUtilities.sln")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        var program = File.ReadAllText(Path.Combine(folder.FullName, "src", "HomeUtilities.App", "MauiProgram.cs"));

        Assert.Contains($"<{section}ViewModel>", program, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex($@"\b(Add|TryAdd)\w*(Transient|Singleton|Scoped)\s*(<[^;]*\b{section}Page\b|\([^;]*typeof\(\s*{section}Page\b)"), program);
    }

    [Fact]
    public void ReadingDateIsTodayAgainWhenTheSectionIsEntered()
    {
        var kit = new ContractTestKit(Today);
        var vm = kit.CreateReadings();
        vm.ReadingDate = new DateOnly(2026, 9, 1);

        vm.OnSectionEntered();

        Assert.Equal(Today, vm.ReadingDate);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task PhotoAndNoteWithoutAValueStayOnlyOnTheSameDay(int daysAway, bool kept)
    {
        var kit = new ContractTestKit(Today);
        var meter = new Meter { PropertyId = kit.Property.Id, Resource = MeterResource.ColdWater, Unit = MeterUnit.M3, InstalledOn = new DateOnly(2020, 1, 1) };
        meter.Registers.Add(MeterRegister.CreateDefault(meter.Id));
        kit.Meters.Stored.Add(meter);
        var vm = kit.CreateReadings();
        await vm.ReloadAsync();
        var card = vm.Groups.Single().Cards.Single();
        card.Photo = FakeMediaService.Photo("meter.jpg", "image/jpeg");
        card.Rows.Single().NoteText = "note";

        await vm.OnDisappearingAsync();
        kit.Clock.Today = Today.AddDays(daysAway);
        vm.OnSectionEntered();

        Assert.Equal(kept, card.HasPhoto);
        Assert.Equal(kept ? "note" : string.Empty, card.Rows.Single().NoteText);
        Assert.Equal(Today.AddDays(daysAway), vm.ReadingDate);
    }

    [Fact]
    public async Task ReadingDateStaysWhileValuesAreTyped_AndAfterDontSaveNothingIsLeft()
    {
        var kit = new ContractTestKit(Today);
        var meter = new Meter { PropertyId = kit.Property.Id, Resource = MeterResource.ColdWater, Unit = MeterUnit.M3, InstalledOn = new DateOnly(2020, 1, 1) };
        meter.Registers.Add(MeterRegister.CreateDefault(meter.Id));
        kit.Meters.Stored.Add(meter);
        var vm = kit.CreateReadings();
        await vm.ReloadAsync();
        var row = vm.Groups.Single().Cards.Single().Rows.Single();
        var chosen = new DateOnly(2026, 10, 1);
        vm.ReadingDate = chosen;
        row.ValueText = "12";
        row.NoteText = "note";

        vm.OnSectionEntered();
        Assert.Equal(chosen, vm.ReadingDate);

        kit.Dialogs.UnsavedChoice = UnsavedChangesChoice.DontSave;
        Assert.True(await vm.CanLeaveAsync());
        vm.OnSectionEntered();

        Assert.Equal(string.Empty, row.ValueText);
        Assert.Equal(string.Empty, row.NoteText);
        Assert.Equal(Today, vm.ReadingDate);
    }

    [Fact]
    public async Task BillsShowTheSharedFiltersAsTheyAreWhenTheListAppearsAgain()
    {
        var kit = new BillTestKit(Today);
        var water = kit.AddWaterContract(tariff: false);
        kit.AddBill(water, new YearMonth(2026, 9), 50m);
        var vm = kit.CreateBills();
        await vm.OnAppearingAsync();
        Assert.Single(vm.Items);

        // What an "All bills" page does while this list is hidden.
        kit.Filter.PropertyId = water.PropertyId;
        kit.Filter.Status = BillStatusFilter.Paid;
        await vm.OnAppearingAsync();

        Assert.Empty(vm.Items);
    }

    [Fact]
    public async Task PaymentsShowTheSharedFiltersAsTheyAreWhenTheListAppearsAgain()
    {
        var kit = new BillTestKit(Today);
        var water = kit.AddWaterContract(tariff: false);
        kit.Payments.Add(new Core.Billing.Payment { Amount = 10m, PaidOn = Today, ContractId = water.Id, PropertyId = water.PropertyId });
        var other = kit.AddWaterContract("Other", tariff: false);
        var vm = kit.CreatePayments();
        await vm.OnAppearingAsync();
        Assert.Single(vm.Items);

        kit.PaymentFilter.ContractId = other.Id;
        await vm.OnAppearingAsync();

        Assert.Empty(vm.Items);
    }
}
