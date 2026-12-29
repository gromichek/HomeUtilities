using HomeUtilities.Core.Sync;
using HomeUtilities.Core.TestMode;

namespace HomeUtilities.Core.Tests.TestMode;

public sealed class TestModeRuleTests
{
    private const string Real = @"C:\Users\u\AppData\Local\App\Data";

    [Fact]
    public void Unset_NormalBuild_IsNormal() =>
        Assert.Equal(new DataMode(DataModeKind.Normal), TestModeRule.Decide(null, testOnlyBuild: false, Real));

    [Fact]
    public void Unset_TestOnlyBuild_Refuses() =>
        Assert.Equal(DataModeKind.Refuse, TestModeRule.Decide(null, testOnlyBuild: true, Real).Kind);

    [Theory]
    [InlineData(@"D:\t\a", @"D:\t\a")]
    [InlineData(@"d:/t/a/", @"D:\t\a")]
    [InlineData(@"C:\Users\u\AppData\Local\App\DataTest", @"C:\Users\u\AppData\Local\App\DataTest")]
    public void SeparateFolder_IsTest(string value, string folder)
    {
        foreach (var testOnly in new[] { false, true })
        {
            Assert.Equal(new DataMode(DataModeKind.Test, folder), TestModeRule.Decide(value, testOnly, Real));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"t\a")]
    [InlineData(@"\t\a")]
    [InlineData(@"D:t\a")]
    [InlineData(@"\\server\share\a")]
    [InlineData(@"\\?\C:\Users\u\AppData\Local\App\Data")]
    [InlineData(Real)]
    [InlineData(@"c:\users\U\appdata\local\APP\data\")]
    [InlineData(@"C:\Users\u\AppData\Local\App\Data\test")]
    [InlineData(@"C:\Users\u\AppData\Local\App")]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Users\u\AppData\Local\App\x\..\Data")]
    [InlineData(@"C:\Users\u\AppData\Local\App\Data.")]
    [InlineData(@"C:/Users/u/AppData/Local/App/./Data")]
    public void UnusableValue_Refuses(string value)
    {
        var mode = TestModeRule.Decide(value, testOnlyBuild: false, Real);

        Assert.Equal(DataModeKind.Refuse, mode.Kind);
        Assert.Null(mode.Folder);
        Assert.False(string.IsNullOrEmpty(mode.Reason));
    }

    [Fact]
    public void UnknownRealFolder_Refuses() =>
        Assert.Equal(DataModeKind.Refuse, TestModeRule.Decide(@"D:\t", testOnlyBuild: false, string.Empty).Kind);

    [Fact]
    public async Task BlockedStorage_ThrowsOnEveryMember()
    {
        ISyncStorage storage = new BlockedSyncStorage();
        Func<Task>[] calls =
        [
            () => storage.ListAsync(string.Empty),
            () => storage.UploadAsync("a", new MemoryStream()),
            () => storage.DownloadAsync("a"),
            () => storage.DeleteAsync("a"),
        ];

        foreach (var call in calls)
        {
            var error = await Assert.ThrowsAsync<SyncException>(call);
            Assert.Equal(SyncErrorKind.NotConfigured, error.Kind);
        }
    }
}
